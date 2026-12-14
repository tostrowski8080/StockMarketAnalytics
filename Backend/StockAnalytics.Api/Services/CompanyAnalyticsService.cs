using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services;

public interface ICompanyAnalyticsService
{
    Task<List<CompanySummaryDto>> GetCompaniesAsync(string? search, string? sector, bool includeIndices, CancellationToken ct = default);
    Task<List<ScreenerItemDto>> GetScreenerDataAsync(CancellationToken ct = default);
    Task<CompanyProfileResponseDto> GetCompanyProfileAsync(string ticker, CancellationToken ct = default);
    Task<List<ChartPointDto>> GetCompanyChartAsync(string ticker, string range, CancellationToken ct = default);
    Task<List<FinancialReportItemDto>> GetCompanyFinancialsAsync(string ticker, string period, CancellationToken ct = default);
}

public class CompanyAnalyticsService(AppDbContext db) : ICompanyAnalyticsService
{
    public async Task<List<CompanySummaryDto>> GetCompaniesAsync(
        string? search, string? sector, bool includeIndices, CancellationToken ct = default)
    {
        var query = db.Companies.AsNoTracking().AsQueryable();

        if (!includeIndices) query = query.Where(c => !c.IsIndex);
        if (!string.IsNullOrWhiteSpace(sector)) query = query.Where(c => c.Sector == sector);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c => c.Ticker.ToLower().Contains(term) || c.Name.ToLower().Contains(term));
        }

        return await query
            .OrderByDescending(c => c.IsIndex)
            .ThenBy(c => c.Ticker)
            .Select(c => new CompanySummaryDto(
                c.Ticker, c.Name, c.Sector, c.Currency, c.IsIndex,
                c.CurrentPrice, c.DailyChangePct, c.WeeklyChangePct,
                c.DailyVolume, c.DailyTurnover, c.MarketCap,
                c.PeRatio, c.PbRatio, c.EvToEbitda, c.DividendYield))
            .ToListAsync(ct);
    }

    public async Task<List<ScreenerItemDto>> GetScreenerDataAsync(CancellationToken ct = default)
    {
        var allCompanies = await db.Companies.AsNoTracking().ToListAsync(ct);
        var stocks = allCompanies.Where(c => !c.IsIndex).OrderBy(c => c.Ticker).ToList();

        var oneYearAgo = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1));
        var candlesByCompany = (await db.HistoricalCandles
                .AsNoTracking()
                .Where(h => h.Date >= oneYearAgo)
                .OrderBy(h => h.Date)
                .ToListAsync(ct))
            .GroupBy(c => c.CompanyId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var sp500Candles = candlesByCompany.GetValueOrDefault(allCompanies.FirstOrDefault(c => c.Ticker == AppConstants.Benchmarks.Us)?.Id ?? 0) ?? [];
        var euCandles = candlesByCompany.GetValueOrDefault(allCompanies.FirstOrDefault(c => c.Ticker == AppConstants.Benchmarks.Eu)?.Id ?? 0) ?? [];

        var latestReportByCompany = (await db.FinancialReports
                .AsNoTracking()
                .ToListAsync(ct))
            .GroupBy(r => r.CompanyId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.ReportDate)
                      .ThenByDescending(r => r.Revenue > 0m)
                      .ThenBy(r => r.PeriodType == AppConstants.Periods.Annual ? 0 : 1)
                      .First());

        var result = new List<ScreenerItemDto>(stocks.Count);
        foreach (var s in stocks)
        {
            var risk = RiskStatisticsCalculator.Calculate(
             candlesByCompany.GetValueOrDefault(s.Id) ?? [],
             s.Currency is "PLN" or "EUR" ? euCandles : sp500Candles);

            decimal? netMargin = null, debtToEquity = null;
            if (latestReportByCompany.TryGetValue(s.Id, out var rep))
            {
                if (rep.Revenue > 0) netMargin = Math.Round((rep.NetIncome / rep.Revenue) * 100m, 2);
                if (rep.TotalEquity > 0) debtToEquity = Math.Round(rep.TotalDebt / rep.TotalEquity, 2);
            }

            result.Add(new ScreenerItemDto(
                s.Ticker, s.Name, s.Sector, s.Currency, s.CurrentPrice,
                s.DailyChangePct, s.WeeklyChangePct, risk.Return1YPct,
                s.MarketCap, s.DailyTurnover, s.PeRatio, s.PbRatio, s.EvToEbitda, s.DividendYield,
                netMargin, debtToEquity, risk.VolatilityPct, risk.Beta, risk.MaxDrawdownPct));
        }

        return result;
    }

    public async Task<CompanyProfileResponseDto> GetCompanyProfileAsync(string ticker, CancellationToken ct = default)
    {
        var company = await FindCompanyOrThrowAsync(ticker, ct);
        var oneYearAgo = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1));

        var yearCandles = await db.HistoricalCandles
            .AsNoTracking()
            .Where(h => h.CompanyId == company.Id && h.Date >= oneYearAgo)
            .OrderBy(h => h.Date)
            .ToListAsync(ct);

        decimal high52 = yearCandles.Count > 0 ? Math.Max(company.DailyHigh, yearCandles.Max(c => c.High)) : company.DailyHigh;
        decimal low52 = yearCandles.Count > 0
            ? (company.DailyLow > 0 ? Math.Min(company.DailyLow, yearCandles.Min(c => c.Low)) : yearCandles.Min(c => c.Low))
            : company.DailyLow;

        string benchTicker = company.Currency is "PLN" or "EUR" ? AppConstants.Benchmarks.Eu : AppConstants.Benchmarks.Us;
        var benchEntity = await db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Ticker == benchTicker, ct);
        var benchCandles = benchEntity is not null
            ? await db.HistoricalCandles.AsNoTracking().Where(h => h.CompanyId == benchEntity.Id && h.Date >= oneYearAgo).OrderBy(h => h.Date).ToListAsync(ct)
            : [];

        var risk = RiskStatisticsCalculator.Calculate(yearCandles, benchCandles);

        var latestReport = (await db.FinancialReports
                .AsNoTracking()
                .Where(r => r.CompanyId == company.Id)
                .ToListAsync(ct))
            .OrderByDescending(r => r.ReportDate)
            .ThenByDescending(r => r.Revenue > 0m)
            .ThenBy(r => r.PeriodType == AppConstants.Periods.Annual ? 0 : 1)
            .FirstOrDefault();

        decimal? netMargin = latestReport is not null && latestReport.Revenue > 0
            ? Math.Round((latestReport.NetIncome / latestReport.Revenue) * 100m, 2)
            : null;

        var sectorPeers = await db.Companies
            .AsNoTracking()
            .Where(c => !c.IsIndex && c.Sector == company.Sector)
            .ToListAsync(ct);

        var benchmark = new SectorBenchmarkDto(
            Sector: company.Sector,
            PeerCount: sectorPeers.Count,
            AvgPeRatio: SafeAverage(sectorPeers.Where(p => p.PeRatio is > 0 and < 300).Select(p => p.PeRatio!.Value)),
            AvgPbRatio: SafeAverage(sectorPeers.Where(p => p.PbRatio is > 0 and < 200).Select(p => p.PbRatio!.Value)),
            AvgEvToEbitda: SafeAverage(sectorPeers.Where(p => p.EvToEbitda is > 0 and < 200).Select(p => p.EvToEbitda!.Value)),
            AvgDividendYield: SafeAverage(sectorPeers.Where(p => p.DividendYield is >= 0).Select(p => p.DividendYield!.Value))
        );

        return new CompanyProfileResponseDto(
            company.Ticker, company.Name, company.Sector, company.Currency, company.IsIndex,
            company.CurrentPrice, company.PreviousClose, company.DailyOpen, company.DailyHigh, company.DailyLow,
            company.DailyChangePct, company.WeeklyChangePct, company.DailyVolume, company.WeeklyVolume,
            company.DailyTurnover, company.MarketCap, company.SharesOutstanding,
            company.PeRatio, company.PbRatio, company.EvToEbitda, company.DividendYield,
            high52, low52, risk.Return1YPct, risk.VolatilityPct, risk.Beta, risk.MaxDrawdownPct,
            netMargin, benchTicker, company.LastUpdated, benchmark);
    }

    public async Task<List<ChartPointDto>> GetCompanyChartAsync(string ticker, string range, CancellationToken ct = default)
    {
        var company = await FindCompanyOrThrowAsync(ticker, ct);
        string normalizedRange = range.ToLowerInvariant();

        if (normalizedRange is "1d" or "5d")
        {
            var latestTs = await db.IntradayQuotes
                .AsNoTracking()
                .Where(q => q.CompanyId == company.Id)
                .MaxAsync(q => (DateTime?)q.Timestamp, ct);

            if (latestTs.HasValue)
            {
                var fromUtc = normalizedRange == "1d"
                    ? latestTs.Value.AddHours(-24)
                    : latestTs.Value.AddDays(-7);

                var intraday = await db.IntradayQuotes
                    .AsNoTracking()
                    .Where(q => q.CompanyId == company.Id && q.Timestamp >= fromUtc)
                    .OrderBy(q => q.Timestamp)
                    .ToListAsync(ct);

                if (normalizedRange == "1d" && intraday.Count > 0)
                {
                    var latestDay = intraday.Last().Timestamp.Date;
                    var sameDay = intraday.Where(q => q.Timestamp.Date == latestDay).ToList();
                    if (sameDay.Count > 0)
                        intraday = sameDay;
                }

                if (intraday.Count > 0)
                {
                    return intraday
                        .GroupBy(q => new DateTimeOffset(q.Timestamp, TimeSpan.Zero).ToUnixTimeSeconds())
                        .Select(g =>
                        {
                            var item = g.Last();
                            return new ChartPointDto(
                                item.Timestamp.ToString("yyyy-MM-dd HH:mm"),
                                g.Key,
                                item.Price, item.Price, item.Price, item.Price,
                                item.Volume);
                        })
                        .OrderBy(x => x.UnixTimestamp)
                        .ToList();
                }
            }
        }

        var referenceDate = await db.HistoricalCandles
            .AsNoTracking()
            .Where(h => h.CompanyId == company.Id)
            .MaxAsync(h => (DateOnly?)h.Date, ct) ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var startDate = normalizedRange switch
        {
            "1d" => referenceDate,
            "5d" => referenceDate.AddDays(-7),
            "1m" => referenceDate.AddMonths(-1),
            "3m" => referenceDate.AddMonths(-3),
            "1y" => referenceDate.AddYears(-1),
            _ => referenceDate.AddYears(-5)
        };

        var candles = await db.HistoricalCandles
            .AsNoTracking()
            .Where(h => h.CompanyId == company.Id && h.Date >= startDate)
            .OrderBy(h => h.Date)
            .ToListAsync(ct);

        return candles.Select(c =>
        {
            var unix = new DateTimeOffset(c.Date.Year, c.Date.Month, c.Date.Day, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
            return new ChartPointDto(c.Date.ToString("yyyy-MM-dd"), unix, c.Open, c.High, c.Low, c.Close, c.Volume);
        }).ToList();
    }

    public async Task<List<FinancialReportItemDto>> GetCompanyFinancialsAsync(string ticker, string period, CancellationToken ct = default)
    {
        var company = await FindCompanyOrThrowAsync(ticker, ct);
        string normalizedPeriod = string.Equals(period, AppConstants.Periods.Annual, StringComparison.OrdinalIgnoreCase)
            ? AppConstants.Periods.Annual
            : AppConstants.Periods.Quarterly;

        var reports = await db.FinancialReports
            .AsNoTracking()
            .Where(r => r.CompanyId == company.Id && r.PeriodType == normalizedPeriod)
            .OrderBy(r => r.ReportDate)
            .ToListAsync(ct);

        var result = new List<FinancialReportItemDto>(reports.Count);
        for (int i = 0; i < reports.Count; i++)
        {
            var curr = reports[i];

            var prev = reports
                .Where(r => r.ReportDate < curr.ReportDate)
                .Select(r => new { Report = r, DaysDiff = curr.ReportDate.DayNumber - r.ReportDate.DayNumber })
                .Where(x => x.DaysDiff is >= 320 and <= 410)
                .OrderBy(x => Math.Abs(x.DaysDiff - 365))
                .Select(x => x.Report)
                .FirstOrDefault();

            if (prev is null && normalizedPeriod == AppConstants.Periods.Annual && i > 0)
                prev = reports[i - 1];

            decimal? revYoY = prev is not null && prev.Revenue != 0
                ? Math.Round(((curr.Revenue - prev.Revenue) / Math.Abs(prev.Revenue)) * 100m, 2)
                : null;
            decimal? netIncYoY = prev is not null && prev.NetIncome != 0
                ? Math.Round(((curr.NetIncome - prev.NetIncome) / Math.Abs(prev.NetIncome)) * 100m, 2)
                : null;
            decimal? netMargin = curr.Revenue > 0 ? Math.Round((curr.NetIncome / curr.Revenue) * 100m, 2) : null;
            decimal? debtToEquity = curr.TotalEquity > 0 ? Math.Round(curr.TotalDebt / curr.TotalEquity, 2) : null;

            string label = normalizedPeriod == AppConstants.Periods.Quarterly
                ? $"{curr.FiscalYear} Q{curr.FiscalQuarter ?? 1}"
                : $"FY {curr.FiscalYear}";

            result.Add(new FinancialReportItemDto(
                label, curr.PeriodType, curr.FiscalYear, curr.FiscalQuarter, curr.ReportDate,
                curr.Revenue, revYoY, curr.NetIncome, netIncYoY, curr.Ebitda,
                curr.TotalDebt, curr.CashAndEquiv, curr.TotalEquity, netMargin, debtToEquity));
        }

        return result;
    }

    private async Task<Company> FindCompanyOrThrowAsync(string ticker, CancellationToken ct)
    {
        var decoded = Uri.UnescapeDataString(ticker);
        var company = await db.Companies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Ticker.ToLower() == decoded.ToLower(), ct);

        return company ?? throw new KeyNotFoundException($"Nie znaleziono spółki o symbolu {decoded}.");
    }

    private static decimal? SafeAverage(IEnumerable<decimal> values)
    {
        var list = values.ToList();
        return list.Count > 0 ? Math.Round(list.Average(), 2) : null;
    }
}