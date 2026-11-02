using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services;

public static class ValuationCalculator
{
    /// <summary>
    /// Aktualizuje bieżące notowania spółki, wylicza zmianę 1D, obrót oraz dynamicznie przelicza wskaźniki wyceny.
    /// </summary>
    public static void ApplyLiveQuoteToCompany(
        Company company,
        LiveQuoteData quote,
        IReadOnlyList<FinancialReport> reports)
    {
        if (quote.CurrentPrice <= 0)
            return;

        company.CurrentPrice = quote.CurrentPrice;

        if (quote.PreviousClose > 0)
            company.PreviousClose = quote.PreviousClose;

        if (quote.DailyOpen > 0)
            company.DailyOpen = quote.DailyOpen;

        if (quote.DailyHigh > 0)
            company.DailyHigh = Math.Max(company.DailyHigh, quote.DailyHigh);

        if (quote.DailyLow > 0)
            company.DailyLow = company.DailyLow > 0 ? Math.Min(company.DailyLow, quote.DailyLow) : quote.DailyLow;

        // Zachowujemy wyższy wolumen (np. skonsolidowany z Yahoo vs cząstkowy z IEX Alpaca)
        if (quote.DailyVolume > 0)
            company.DailyVolume = Math.Max(company.DailyVolume, quote.DailyVolume);

        // 1. Zmiana dzienna (1D %)
        if (company.PreviousClose > 0)
        {
            company.DailyChangePct = Math.Round(
                ((company.CurrentPrice - company.PreviousClose) / company.PreviousClose) * 100m, 4);
        }

        // 2. Wartość obrotu dziennego (Cena * Wolumen)
        company.DailyTurnover = Math.Round(company.CurrentPrice * company.DailyVolume, 2);

        // 3. Przeliczenie kapitalizacji i wskaźników wyceny (tylko dla spółek, nie dla indeksów)
        if (!company.IsIndex)
        {
            if (company.SharesOutstanding > 0)
            {
                company.MarketCap = Math.Round(company.CurrentPrice * company.SharesOutstanding, 2);
            }

            RecalculateRatiosFromReports(company, reports);
        }

        company.LastUpdated = DateTime.UtcNow;
    }

    /// <summary>
    /// Przelicza wskaźniki C/Z, C/WK oraz EV/EBITDA na podstawie kapitalizacji i sprawozdań finansowych.
    /// </summary>
    public static void RecalculateRatiosFromReports(Company company, IReadOnlyList<FinancialReport> reports)
    {
        if (company.IsIndex || company.MarketCap <= 0 || reports.Count == 0)
            return;

        var quarterlyReports = reports
            .Where(r => r.PeriodType == "Q")
            .OrderByDescending(r => r.ReportDate)
            .Take(4)
            .ToList();

        var latestReport = quarterlyReports.FirstOrDefault()
            ?? reports.OrderByDescending(r => r.ReportDate).FirstOrDefault();

        if (latestReport is null)
            return;

        // Suma zysku netto i EBITDA z ostatnich 4 kwartałów (TTM) lub z ostatniego raportu rocznego
        decimal ttmNetIncome = quarterlyReports.Count == 4
            ? quarterlyReports.Sum(r => r.NetIncome)
            : reports.Where(r => r.PeriodType == "FY").OrderByDescending(r => r.ReportDate).FirstOrDefault()?.NetIncome ?? 0m;

        decimal ttmEbitda = quarterlyReports.Count == 4
            ? quarterlyReports.Sum(r => r.Ebitda)
            : reports.Where(r => r.PeriodType == "FY").OrderByDescending(r => r.ReportDate).FirstOrDefault()?.Ebitda ?? 0m;

        // C/Z (P/E Ratio) - wyliczamy tylko dla dodatniego zysku netto
        if (ttmNetIncome > 0)
        {
            company.PeRatio = Math.Round(company.MarketCap / ttmNetIncome, 4);
        }

        // C/WK (P/BV Ratio) - wyliczamy dla dodatniego kapitału własnego
        if (latestReport.TotalEquity > 0)
        {
            company.PbRatio = Math.Round(company.MarketCap / latestReport.TotalEquity, 4);
        }

        // EV/EBITDA = (MarketCap + TotalDebt - Cash) / EBITDA TTM
        if (ttmEbitda > 0)
        {
            decimal enterpriseValue = company.MarketCap + latestReport.TotalDebt - latestReport.CashAndEquiv;
            if (enterpriseValue > 0)
            {
                company.EvToEbitda = Math.Round(enterpriseValue / ttmEbitda, 4);
            }
        }
    }

    /// <summary>
    /// Przelicza zmianę tygodniową (1W %) oraz tygodniowy wolumen na podstawie 5 ostatnich sesji w HistoricalCandles.
    /// </summary>
    public static async Task UpdateWeeklyMetricsAsync(AppDbContext db, Company company, CancellationToken ct)
    {
        var recentCandles = await db.HistoricalCandles
            .Where(h => h.CompanyId == company.Id)
            .OrderByDescending(h => h.Date)
            .Take(6)
            .ToListAsync(ct);

        if (recentCandles.Count == 0)
            return;

        var fiveDaysAgoCandle = recentCandles.Count >= 5 ? recentCandles[4] : recentCandles.Last();
        if (fiveDaysAgoCandle.Close > 0 && company.CurrentPrice > 0)
        {
            company.WeeklyChangePct = Math.Round(
                ((company.CurrentPrice - fiveDaysAgoCandle.Close) / fiveDaysAgoCandle.Close) * 100m, 4);
        }

        long pastFourDaysVolume = recentCandles.Take(4).Sum(c => c.Volume);
        company.WeeklyVolume = pastFourDaysVolume + company.DailyVolume;
    }

    /// <summary>
    /// Naturalna konwersja danych teraźniejszych w historyczne:
    /// Agreguje zebrane punkty z tabeli IntradayQuotes z zakończonych dni w dzienne świece HistoricalCandles.
    /// </summary>
    public static async Task RolloverIntradayToHistoricalCandlesAsync(AppDbContext db, int companyId, CancellationToken ct)
    {
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);

        var pastIntradayPoints = await db.IntradayQuotes
            .Where(q => q.CompanyId == companyId && DateOnly.FromDateTime(q.Timestamp) < todayUtc)
            .OrderBy(q => q.Timestamp)
            .ToListAsync(ct);

        if (pastIntradayPoints.Count == 0)
            return;

        var existingDates = await db.HistoricalCandles
            .Where(h => h.CompanyId == companyId)
            .Select(h => h.Date)
            .ToHashSetAsync(ct);

        var groupedByDay = pastIntradayPoints
            .GroupBy(q => DateOnly.FromDateTime(q.Timestamp));

        var newCandles = new List<HistoricalCandle>();

        foreach (var dayGroup in groupedByDay)
        {
            if (existingDates.Contains(dayGroup.Key))
                continue;

            var ordered = dayGroup.OrderBy(x => x.Timestamp).ToList();
            newCandles.Add(new HistoricalCandle
            {
                CompanyId = companyId,
                Date = dayGroup.Key,
                Open = ordered.First().Price,
                High = ordered.Max(x => x.Price),
                Low = ordered.Min(x => x.Price),
                Close = ordered.Last().Price,
                Volume = ordered.Max(x => x.Volume)
            });
        }

        if (newCandles.Count > 0)
        {
            await db.HistoricalCandles.AddRangeAsync(newCandles, ct);
        }

        // Czyszczenie najstarszych punktów Intraday (> 7 dni), by utrzymać lekkość tabeli sesyjnej
        var cutoffDate = DateTime.UtcNow.AddDays(-7);
        await db.IntradayQuotes
            .Where(q => q.CompanyId == companyId && q.Timestamp < cutoffDate)
            .ExecuteDeleteAsync(ct);
    }
}