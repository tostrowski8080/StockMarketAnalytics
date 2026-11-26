using System.Text.Json;
using Microsoft.Extensions.Options;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services.Providers;

public class AlpacaMarketService(
    IHttpClientFactory httpClientFactory,
    IOptions<MarketDataOptions> options,
    ILogger<AlpacaMarketService> logger)
    : IHistoricalCandleProvider, ILiveQuoteProvider
{
    public string ProviderName => "alpaca";
    public bool IsAvailable => options.Value.IsAlpacaConfigured;
    public bool SupportsBatch => true;
    public bool CanHandle(Company company) => !company.IsIndex && company.Currency == "USD";

    public async Task<Dictionary<string, LiveQuoteFetchResult>> GetLiveQuotesAsync(
        IEnumerable<string> tickers, CancellationToken ct = default)
    {
        var results = new Dictionary<string, LiveQuoteFetchResult>(StringComparer.OrdinalIgnoreCase);
        if (!IsAvailable) return results;

        var tickerList = tickers.Where(t => !t.EndsWith(".WA") && !t.StartsWith('^')).ToList();
        if (tickerList.Count == 0) return results;

        try
        {
            var client = httpClientFactory.CreateClient(AppConstants.HttpClients.Alpaca);
            var url = $"https://data.alpaca.markets/v2/stocks/snapshots?symbols={Uri.EscapeDataString(string.Join(",", tickerList))}&feed=iex";

            using var response = await client.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Alpaca Markets Snapshot zwróciło status {Status}", response.StatusCode);
                return results;
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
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

                decimal prevClose = snap.TryGetProperty("prevDailyBar", out var prev) &&
                                    prev.ValueKind == JsonValueKind.Object &&
                                    prev.TryGetProperty("c", out var pc)
                    ? pc.GetDecimal()
                    : price;

                if (price > 0)
                {
                    var quote = new LiveQuoteData(
                        prop.Name, Math.Round(price, 4), Math.Round(prevClose, 4),
                        Math.Round(open, 4), Math.Round(high, 4), Math.Round(low, 4), volume, timestamp);
                    results[prop.Name] = new LiveQuoteFetchResult(quote, []);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("Błąd podczas pobierania paczki Snapshot z Alpaca Markets: {Message}", ex.Message);
        }

        return results;
    }

    public async Task<List<CandleData>> GetHistoricalCandlesAsync(
        string ticker, int years = 5, CancellationToken ct = default)
    {
        var candles = new List<CandleData>();
        if (!IsAvailable || ticker.EndsWith(".WA") || ticker.StartsWith('^'))
            return candles;

        try
        {
            var client = httpClientFactory.CreateClient(AppConstants.HttpClients.Alpaca);
            var start = DateTime.UtcNow.AddYears(-years).ToString("yyyy-MM-dd");
            var url = $"https://data.alpaca.markets/v2/stocks/{Uri.EscapeDataString(ticker)}/bars?timeframe=1Day&start={start}&limit=5000&adjustment=all&feed=iex";

            using var response = await client.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) return candles;

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("bars", out var barsArr) || barsArr.ValueKind != JsonValueKind.Array)
                return candles;

            foreach (var bar in barsArr.EnumerateArray())
            {
                if (!bar.TryGetProperty("t", out var tProp) || !DateTime.TryParse(tProp.GetString(), out var dt))
                    continue;

                candles.Add(new CandleData(
                    DateOnly.FromDateTime(dt.ToUniversalTime()),
                    Math.Round(bar.GetProperty("o").GetDecimal(), 4),
                    Math.Round(bar.GetProperty("h").GetDecimal(), 4),
                    Math.Round(bar.GetProperty("l").GetDecimal(), 4),
                    Math.Round(bar.GetProperty("c").GetDecimal(), 4),
                    bar.GetProperty("v").GetInt64()));
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("Alpaca Historical Bars błąd dla {Ticker}: {Message}", ticker, ex.Message);
        }

        return candles;
    }
}