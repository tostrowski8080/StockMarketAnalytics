using System.Globalization;

namespace StockAnalytics.Api.Services;

public class StooqMarketService(IHttpClientFactory httpClientFactory, ILogger<StooqMarketService> logger)
{
    public async Task<List<CandleData>> GetHistoricalCandlesAsync(
        string ticker, int years = 5, CancellationToken ct = default)
    {
        var candles = new List<CandleData>();
        try
        {
            var stooqSymbol = MapToStooqSymbol(ticker);
            var startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-years));
            var d1 = startDate.ToString("yyyyMMdd");
            var d2 = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyyMMdd");

            var url = $"https://stooq.pl/q/d/l/?s={Uri.EscapeDataString(stooqSymbol)}&d1={d1}&d2={d2}&i=d";
            var client = httpClientFactory.CreateClient("YahooFinance");

            var csvContent = await client.GetStringAsync(url, ct);
            if (string.IsNullOrWhiteSpace(csvContent) || csvContent.Contains("Przekroczono") || csvContent.Contains("Exceeded"))
            {
                logger.LogWarning("Stooq.pl zwrócił limit pobrań lub pustą odpowiedź dla {Ticker}", ticker);
                return candles;
            }

            var lines = csvContent.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (int i = 1; i < lines.Length; i++) // Pomijamy nagłówek: Data,Otwarcie,Najwyzszy,Najnizszy,Zamkniecie,Wolumen
            {
                var cols = lines[i].Split(',');
                if (cols.Length < 5)
                    continue;

                if (!DateOnly.TryParseExact(cols[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    continue;

                if (!decimal.TryParse(cols[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var open) ||
                    !decimal.TryParse(cols[2], NumberStyles.Any, CultureInfo.InvariantCulture, out var high) ||
                    !decimal.TryParse(cols[3], NumberStyles.Any, CultureInfo.InvariantCulture, out var low) ||
                    !decimal.TryParse(cols[4], NumberStyles.Any, CultureInfo.InvariantCulture, out var close))
                    continue;

                long volume = 0L;
                if (cols.Length >= 6 && decimal.TryParse(cols[5], NumberStyles.Any, CultureInfo.InvariantCulture, out var volDec))
                {
                    volume = (long)volDec;
                }

                candles.Add(new CandleData(date, open, high, low, close, volume));
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("Stooq.pl błąd pobierania CSV dla {Ticker}: {Message}", ticker, ex.Message);
        }

        return candles.OrderBy(c => c.Date).ToList();
    }

    private static string MapToStooqSymbol(string ticker)
    {
        return ticker.ToUpperInvariant() switch
        {
            "^GSPC" => "^spx",
            "^NDX" => "^ndq",
            "^DJI" => "^dji",
            "WIG20.WA" => "wig20",
            var pl when pl.EndsWith(".WA") => pl[..^3].ToLowerInvariant(),
            var us => $"{us.ToLowerInvariant()}.us"
        };
    }
}