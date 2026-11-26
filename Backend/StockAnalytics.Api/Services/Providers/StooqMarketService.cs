using Microsoft.Extensions.Options;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;
using System.Globalization;

namespace StockAnalytics.Api.Services.Providers;

public class StooqMarketService(
    IHttpClientFactory httpClientFactory,
    ILogger<StooqMarketService> logger,
    IOptions<MarketDataOptions> options) : IHistoricalCandleProvider, ILiveQuoteProvider
{
    public string ProviderName => "stooq";
    public bool IsAvailable => true;
    public bool SupportsBatch => false;
    public bool CanHandle(Company company) => company.Currency == "PLN";


    public async Task<Dictionary<string, LiveQuoteFetchResult>> GetLiveQuotesAsync(
        IEnumerable<string> tickers, CancellationToken ct = default)
    {
        var results = new Dictionary<string, LiveQuoteFetchResult>(StringComparer.OrdinalIgnoreCase);

        foreach (var ticker in tickers)
        {
            var single = await GetSingleLiveQuoteAsync(ticker, ct);
            if (single is not null)
                results[ticker] = single;
        }

        return results;
    }

    private async Task<LiveQuoteFetchResult?> GetSingleLiveQuoteAsync(string ticker, CancellationToken ct)
    {
        try
        {
            var stooqSymbol = MapToStooqSymbol(ticker);
            var client = httpClientFactory.CreateClient(AppConstants.HttpClients.Stooq);
            var csv = await client.GetStringAsync(
                $"https://stooq.pl/q/l/?s={Uri.EscapeDataString(stooqSymbol)}&f=sd2t2ohlcv&h&e=csv", ct);

            var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (lines.Length < 2) return null;

            var cols = lines[1].Split(',');
            if (cols.Length < 7 || cols[6] == "N/D") return null;

            if (!decimal.TryParse(cols[3], NumberStyles.Any, CultureInfo.InvariantCulture, out var open) ||
                !decimal.TryParse(cols[4], NumberStyles.Any, CultureInfo.InvariantCulture, out var high) ||
                !decimal.TryParse(cols[5], NumberStyles.Any, CultureInfo.InvariantCulture, out var low) ||
                !decimal.TryParse(cols[6], NumberStyles.Any, CultureInfo.InvariantCulture, out var close) ||
                close <= 0)
            {
                return null;
            }

            long vol = cols.Length >= 8 && decimal.TryParse(cols[7], NumberStyles.Any, CultureInfo.InvariantCulture, out var v)
                ? (long)v
                : 0L;

            var quote = new LiveQuoteData(
                Ticker: ticker,
                CurrentPrice: Math.Round(close, 4),
                PreviousClose: Math.Round(open > 0 ? open : close, 4),
                DailyOpen: Math.Round(open, 4),
                DailyHigh: Math.Round(high, 4),
                DailyLow: Math.Round(low, 4),
                DailyVolume: vol,
                TimestampUtc: DateTime.UtcNow
            );

            return new LiveQuoteFetchResult(quote, []);
        }
        catch (Exception ex)
        {
            logger.LogDebug("Stooq Live fallback błąd dla {Ticker}: {Message}", ticker, ex.Message);
            return null;
        }
    }

    public async Task<List<CandleData>> GetHistoricalCandlesAsync(
            string ticker, int years = 5, CancellationToken ct = default)
    {
        var candles = new List<CandleData>();
        var stooqSymbol = MapToStooqSymbol(ticker);
        var minDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-years));

        var apiKeyParam = !string.IsNullOrWhiteSpace(options.Value.StooqApiKey)
            ? $"&apikey={Uri.EscapeDataString(options.Value.StooqApiKey)}"
            : string.Empty;

        string[] endpoints =
        [
            $"https://stooq.pl/q/d/l/?s={Uri.EscapeDataString(stooqSymbol)}&i=d{apiKeyParam}",
            $"https://stooq.com/q/d/l/?s={Uri.EscapeDataString(stooqSymbol)}&i=d{apiKeyParam}"
        ];
        var client = httpClientFactory.CreateClient(AppConstants.HttpClients.Stooq);

        foreach (var url in endpoints)
        {
            try
            {
                var csvContent = await client.GetStringAsync(url, ct);

                if (string.IsNullOrWhiteSpace(csvContent) ||
                    csvContent.Contains("Przekroczono", StringComparison.OrdinalIgnoreCase) ||
                    csvContent.Contains("Exceeded", StringComparison.OrdinalIgnoreCase) ||
                    csvContent.Contains("<html", StringComparison.OrdinalIgnoreCase))
                {
                    logger.LogWarning("Stooq odrzucił lub ograniczył zapytanie ({Url}) dla {Ticker}", url, ticker);
                    continue;
                }

                var lines = csvContent.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                for (int i = 1; i < lines.Length; i++)
                {
                    var cols = lines[i].Split(',');
                    if (cols.Length < 5) continue;

                    if (!DateOnly.TryParseExact(cols[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                        continue;

                    if (date < minDate)
                        continue;

                    if (!decimal.TryParse(cols[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var open) ||
                        !decimal.TryParse(cols[2], NumberStyles.Any, CultureInfo.InvariantCulture, out var high) ||
                        !decimal.TryParse(cols[3], NumberStyles.Any, CultureInfo.InvariantCulture, out var low) ||
                        !decimal.TryParse(cols[4], NumberStyles.Any, CultureInfo.InvariantCulture, out var close) ||
                        close <= 0)
                        continue;

                    long volume = cols.Length >= 6 && decimal.TryParse(cols[5], NumberStyles.Any, CultureInfo.InvariantCulture, out var volDec)
                        ? (long)volDec
                        : 0L;

                    candles.Add(new CandleData(date, open, high, low, close, volume));
                }

                if (candles.Count > 0)
                    break;
            }
            catch (Exception ex)
            {
                logger.LogWarning("Stooq błąd pobierania CSV ({Url}) dla {Ticker}: {Message}", url, ticker, ex.Message);
            }
        }

        return candles
            .GroupBy(c => c.Date)
            .Select(g => g.Last())
            .OrderBy(c => c.Date)
            .ToList();
    }

    private static string MapToStooqSymbol(string ticker) => ticker.ToUpperInvariant() switch
    {
        AppConstants.Benchmarks.Us => "^spx",
        "^NDX" => "^ndq",
        "^DJI" => "^dji",
        AppConstants.Benchmarks.Eu => "^dax",
        var pl when pl.EndsWith(".WA") => pl[..^3].ToLowerInvariant(),
        var us => $"{us.ToLowerInvariant()}.us"
    };
}