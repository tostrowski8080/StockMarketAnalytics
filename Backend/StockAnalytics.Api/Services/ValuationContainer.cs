using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Entities;
using StockAnalytics.Api.Dtos;

namespace StockAnalytics.Api.Services;

public static class ValuationCalculator
{
    public static void ApplyLiveQuoteToCompany(
        Company company,
        LiveQuoteData quote,
        IReadOnlyList<FinancialReport> reports)
    {
        if (quote.CurrentPrice <= 0)
            return;

        bool isSameSessionDay = company.CurrentPrice > 0 &&
                                company.LastUpdated.Date == quote.TimestampUtc.Date;

        company.CurrentPrice = quote.CurrentPrice;

        if (quote.PreviousClose > 0)
            company.PreviousClose = quote.PreviousClose;

        if (quote.DailyOpen > 0)
            company.DailyOpen = quote.DailyOpen;

        if (quote.DailyHigh > 0)
            company.DailyHigh = isSameSessionDay && company.DailyHigh > 0
                ? Math.Max(company.DailyHigh, quote.DailyHigh)
                : quote.DailyHigh;

        if (quote.DailyLow > 0)
            company.DailyLow = isSameSessionDay && company.DailyLow > 0
                ? Math.Min(company.DailyLow, quote.DailyLow)
                : quote.DailyLow;

        if (quote.DailyVolume > 0)
            company.DailyVolume = isSameSessionDay
                ? Math.Max(company.DailyVolume, quote.DailyVolume)
                : quote.DailyVolume;

        if (company.PreviousClose > 0)
        {
            company.DailyChangePct = Math.Round(
                ((company.CurrentPrice - company.PreviousClose) / company.PreviousClose) * 100m, 4);
        }

        company.DailyTurnover = Math.Round(company.CurrentPrice * company.DailyVolume, 2);

        if (!company.IsIndex)
        {
            if (company.SharesOutstanding > 0)
                company.MarketCap = Math.Round(company.CurrentPrice * company.SharesOutstanding, 2);

            RecalculateRatiosFromReports(company, reports);
        }

        company.LastUpdated = quote.TimestampUtc > DateTime.MinValue ? quote.TimestampUtc : DateTime.UtcNow;
    }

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

        decimal ttmNetIncome = quarterlyReports.Count == 4
            ? quarterlyReports.Sum(r => r.NetIncome)
            : reports.Where(r => r.PeriodType == "FY").OrderByDescending(r => r.ReportDate).FirstOrDefault()?.NetIncome ?? 0m;

        decimal ttmEbitda = quarterlyReports.Count == 4
            ? quarterlyReports.Sum(r => r.Ebitda)
            : reports.Where(r => r.PeriodType == "FY").OrderByDescending(r => r.ReportDate).FirstOrDefault()?.Ebitda ?? 0m;

        if (ttmNetIncome > 0)
        {
            company.PeRatio = Math.Round(company.MarketCap / ttmNetIncome, 4);
        }

        if (latestReport.TotalEquity > 0)
        {
            company.PbRatio = Math.Round(company.MarketCap / latestReport.TotalEquity, 4);
        }

        if (ttmEbitda > 0)
        {
            decimal enterpriseValue = company.MarketCap + latestReport.TotalDebt - latestReport.CashAndEquiv;
            if (enterpriseValue > 0)
            {
                company.EvToEbitda = Math.Round(enterpriseValue / ttmEbitda, 4);
            }
        }
    }

    public static void UpdateWeeklyMetrics(Company company, IReadOnlyList<HistoricalCandle> recentCandlesDescending)
    {
        if (recentCandlesDescending.Count == 0)
            return;

        bool latestIsCurrentPrice = Math.Abs(recentCandlesDescending[0].Close - company.CurrentPrice) < 0.0001m;
        int targetIndex = latestIsCurrentPrice && recentCandlesDescending.Count >= 6
            ? 5
            : Math.Min(4, recentCandlesDescending.Count - 1);

        var fiveDaysAgoCandle = recentCandlesDescending[targetIndex];
        if (fiveDaysAgoCandle.Close > 0 && company.CurrentPrice > 0)
        {
            company.WeeklyChangePct = Math.Round(
                ((company.CurrentPrice - fiveDaysAgoCandle.Close) / fiveDaysAgoCandle.Close) * 100m, 4);
        }

        long pastFourDaysVolume = recentCandlesDescending.Skip(latestIsCurrentPrice ? 1 : 0).Take(4).Sum(c => c.Volume);
        company.WeeklyVolume = pastFourDaysVolume + company.DailyVolume;
    }

    public static async Task UpdateWeeklyMetricsAsync(AppDbContext db, Company company, CancellationToken ct)
    {
        var recentCandles = await db.HistoricalCandles
            .AsNoTracking()
            .Where(h => h.CompanyId == company.Id)
            .OrderByDescending(h => h.Date)
            .Take(6)
            .ToListAsync(ct);

        UpdateWeeklyMetrics(company, recentCandles);
    }

    public static async Task RolloverIntradayToHistoricalCandlesAsync(AppDbContext db, int companyId, CancellationToken ct)
    {
        var todayStartUtc = DateTime.UtcNow.Date;

        var pastIntradayPoints = await db.IntradayQuotes
            .Where(q => q.CompanyId == companyId && q.Timestamp < todayStartUtc)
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
            var nonZeroVolumes = ordered.Where(x => x.Volume > 0).Select(x => x.Volume).ToList();

            long dayVolume = 0L;
            if (nonZeroVolumes.Count > 0)
            {
                bool isCumulative = true;
                for (int i = 1; i < nonZeroVolumes.Count; i++)
                {
                    if (nonZeroVolumes[i] < nonZeroVolumes[i - 1])
                    {
                        isCumulative = false;
                        break;
                    }
                }
                dayVolume = isCumulative ? nonZeroVolumes.Max() : nonZeroVolumes.Sum();
            }

            newCandles.Add(new HistoricalCandle
            {
                CompanyId = companyId,
                Date = dayGroup.Key,
                Open = ordered.First().Price,
                High = ordered.Max(x => x.Price),
                Low = ordered.Min(x => x.Price),
                Close = ordered.Last().Price,
                Volume = dayVolume
            });
        }

        if (newCandles.Count > 0)
        {
            await db.HistoricalCandles.AddRangeAsync(newCandles, ct);
        }

        var cutoffDate = DateTime.UtcNow.AddDays(-7);
        await db.IntradayQuotes
            .Where(q => q.CompanyId == companyId && q.Timestamp < cutoffDate)
            .ExecuteDeleteAsync(ct);
    }
}