using System.Text.Json;

namespace StockAnalytics.Api.Services;

public class AlpacaMarketService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<AlpacaMarketService> logger)
{
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(configuration["MarketData:AlpacaApiKeyId"]) &&
        !string.IsNullOrWhiteSpace(configuration["MarketData:AlpacaApiSecretKey"]);

    /// <summary>
    /// Pobiera bieżące notowania (Snapshots) dla wszystkich amerykańskich spółek w jednym zapytaniu HTTP.
    /// </summary>
    public async Task<Dictionary<string, LiveQuoteData>> GetBatchSnapshotsAsync(
        IEnumerable<string> usTickers, CancellationToken ct = default)
    {
        var results = new Dictionary<string, LiveQuoteData>(StringComparer.OrdinalIgnoreCase);
        if (!IsConfigured)
            return results;

        var tickerList = usTickers.Where(t => !t.EndsWith(".WA") && !t.StartsWith('^')).ToList();
        if (tickerList.Count == 0)
            return results;

        try
        {
            var client = CreateAuthenticatedClient();
            var symbolsParam = Uri.EscapeDataString(string.Join(",", tickerList));
            var url = $"https://data.alpaca.markets/v2/stocks/snapshots?symbols={symbolsParam}&feed=iex";

            using var response = await client.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Alpaca Markets Snapshot zwróciło status {Status}", response.StatusCode);
                return results;
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                var ticker = prop.Name;
                var snap = prop.Value;

                decimal price = 0m;
                DateTime timestamp = DateTime.UtcNow;

                if (snap.TryGetProperty("latestTrade", out var trade) && trade.ValueKind == JsonValueKind.Object)
                {
                    price = trade.TryGetProperty("p", out var p) ? p.GetDecimal() : 0m;
                    if (trade.TryGetProperty("t", out var tStr) && DateTime.TryParse(tStr.GetString(), out var parsedDt))
                        timestamp = parsedDt.ToUniversalTime();
                }

                decimal open = price, high = price, low = price;
                long volume = 0L;

                if (snap.TryGetProperty("dailyBar", out var daily) && daily.ValueKind == JsonValueKind.Object)
                {
                    open = daily.TryGetProperty("o", out var o) ? o.GetDecimal() : price;
                    high = daily.TryGetProperty("h", out var h) ? h.GetDecimal() : price;
                    low = daily.TryGetProperty("l", out var l) ? l.GetDecimal() : price;
                    volume = daily.TryGetProperty("v", out var v) ? v.GetInt64() : 0L;
                    if (price <= 0 && daily.TryGetProperty("c", out var c))
                        price = c.GetDecimal();
                }

                decimal prevClose = price;
                if (snap.TryGetProperty("prevDailyBar", out var prev) && prev.ValueKind == JsonValueKind.Object)
                {
                    prevClose = prev.TryGetProperty("c", out var pc) ? pc.GetDecimal() : price;
                }

                if (price > 0)
                {
                    results[ticker] = new LiveQuoteData(
                        Ticker: ticker,
                        CurrentPrice: Math.Round(price, 4),
                        PreviousClose: Math.Round(prevClose, 4),
                        DailyOpen: Math.Round(open, 4),
                        DailyHigh: Math.Round(high, 4),
                        DailyLow: Math.Round(low, 4),
                        DailyVolume: volume,
                        TimestampUtc: timestamp
                    );
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("Błąd podczas pobierania paczki Snapshot z Alpaca Markets: {Message}", ex.Message);
        }

        return results;
    }

    /// <summary>
    /// Alternatywne pobieranie świec historycznych dla spółki amerykańskiej z Alpaca Markets API v2.
    /// </summary>
    public async Task<List<CandleData>> GetHistoricalCandlesAsync(
        string ticker, int years = 5, CancellationToken ct = default)
    {
        var candles = new List<CandleData>();
        if (!IsConfigured || ticker.EndsWith(".WA") || ticker.StartsWith('^'))
            return candles;

        try
        {
            var client = CreateAuthenticatedClient();
            var start = DateTime.UtcNow.AddYears(-years).ToString("yyyy-MM-dd");
            var url = $"https://data.alpaca.markets/v2/stocks/{Uri.EscapeDataString(ticker)}/bars?timeframe=1Day&start={start}&limit=5000&adjustment=all&feed=iex";

            using var response = await client.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
                return candles;

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("bars", out var barsArr) || barsArr.ValueKind != JsonValueKind.Array)
                return candles;

            foreach (var bar in barsArr.EnumerateArray())
            {
                if (!bar.TryGetProperty("t", out var tProp) || !DateTime.TryParse(tProp.GetString(), out var dt))
                    continue;

                candles.Add(new CandleData(
                    Date: DateOnly.FromDateTime(dt.ToUniversalTime()),
                    Open: Math.Round(bar.GetProperty("o").GetDecimal(), 4),
                    High: Math.Round(bar.GetProperty("h").GetDecimal(), 4),
                    Low: Math.Round(bar.GetProperty("l").GetDecimal(), 4),
                    Close: Math.Round(bar.GetProperty("c").GetDecimal(), 4),
                    Volume: bar.GetProperty("v").GetInt64()
                ));
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("Alpaca Historical Bars błąd dla {Ticker}: {Message}", ticker, ex.Message);
        }

        return candles;
    }

    private HttpClient CreateAuthenticatedClient()
    {
        var client = httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Add("APCA-API-KEY-ID", configuration["MarketData:AlpacaApiKeyId"]);
        client.DefaultRequestHeaders.Add("APCA-API-SECRET-KEY", configuration["MarketData:AlpacaApiSecretKey"]);
        client.Timeout = TimeSpan.FromSeconds(15);
        return client;
    }
}