using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/companies")]
public class CompaniesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetCompanies(
        [FromQuery] string? search = null,
        [FromQuery] string? sector = null,
        [FromQuery] bool includeIndices = true,
        CancellationToken ct = default)
    {
        var query = db.Companies.AsNoTracking().AsQueryable();

        if (!includeIndices)
            query = query.Where(c => !c.IsIndex);

        if (!string.IsNullOrWhiteSpace(sector))
            query = query.Where(c => c.Sector == sector);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c => c.Ticker.ToLower().Contains(term) || c.Name.ToLower().Contains(term));
        }

        var list = await query
            .OrderByDescending(c => c.IsIndex)
            .ThenBy(c => c.Ticker)
            .Select(c => new
            {
                c.Ticker,
                c.Name,
                c.Sector,
                c.Currency,
                c.IsIndex,
                c.CurrentPrice,
                c.DailyChangePct,
                c.WeeklyChangePct,
                c.DailyVolume,
                c.DailyTurnover,
                c.MarketCap,
                c.PeRatio,
                c.PbRatio,
                c.EvToEbitda,
                c.DividendYield
            })
            .ToListAsync(ct);

        return Ok(list);
    }

    /// <summary>
    /// Wielokryterialny Skaner Spółek (Stock Screener) – zwraca komplet wskaźników wyceny,
    /// marż finansowych, rocznych stóp zwrotu oraz statystyk ryzyka (Beta, Zmienność, Max Drawdown).
    /// </summary>
    [HttpGet("screener")]
    public async Task<ActionResult<List<ScreenerItemDto>>> GetScreenerData(CancellationToken ct)
    {
        var allCompanies = await db.Companies.AsNoTracking().ToListAsync(ct);
        var stocks = allCompanies.Where(c => !c.IsIndex).OrderBy(c => c.Ticker).ToList();

        var oneYearAgo = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1));
        var recentCandles = await db.HistoricalCandles
            .AsNoTracking()
            .Where(h => h.Date >= oneYearAgo)
            .OrderBy(h => h.Date)
            .ToListAsync(ct);

        var candlesByCompany = recentCandles
            .GroupBy(c => c.CompanyId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var sp500Id = allCompanies.FirstOrDefault(c => c.Ticker == "^GSPC")?.Id ?? 0;
        var wig20Id = allCompanies.FirstOrDefault(c => c.Ticker == "WIG20.WA")?.Id ?? 0;

        var sp500Candles = candlesByCompany.GetValueOrDefault(sp500Id) ?? [];
        var wig20Candles = candlesByCompany.GetValueOrDefault(wig20Id) ?? [];

        var allReports = await db.FinancialReports
            .AsNoTracking()
            .OrderByDescending(r => r.ReportDate)
            .ToListAsync(ct);

        var latestReportByCompany = allReports
            .GroupBy(r => r.CompanyId)
            .ToDictionary(g => g.Key, g => g.First());

        var result = new List<ScreenerItemDto>(stocks.Count);

        foreach (var s in stocks)
        {
            var sCandles = candlesByCompany.GetValueOrDefault(s.Id) ?? [];
            var benchCandles = s.Currency == "PLN" ? wig20Candles : sp500Candles;

            var risk = RiskStatisticsCalculator.Calculate(sCandles, benchCandles);

            decimal? netMargin = null;
            decimal? debtToEquity = null;

            if (latestReportByCompany.TryGetValue(s.Id, out var rep))
            {
                if (rep.Revenue > 0)
                    netMargin = Math.Round((rep.NetIncome / rep.Revenue) * 100m, 2);

                if (rep.TotalEquity > 0)
                    debtToEquity = Math.Round(rep.TotalDebt / rep.TotalEquity, 2);
            }

            result.Add(new ScreenerItemDto(
                Ticker: s.Ticker,
                Name: s.Name,
                Sector: s.Sector,
                Currency: s.Currency,
                CurrentPrice: s.CurrentPrice,
                DailyChangePct: s.DailyChangePct,
                WeeklyChangePct: s.WeeklyChangePct,
                Return1YPct: risk.Return1YPct,
                MarketCap: s.MarketCap,
                DailyTurnover: s.DailyTurnover,
                PeRatio: s.PeRatio,
                PbRatio: s.PbRatio,
                EvToEbitda: s.EvToEbitda,
                DividendYield: s.DividendYield,
                NetMarginPct: netMargin,
                DebtToEquityRatio: debtToEquity,
                VolatilityPct: risk.VolatilityPct,
                Beta: risk.Beta,
                MaxDrawdownPct: risk.MaxDrawdownPct
            ));
        }

        return Ok(result);
    }

    /// <summary>
    /// Zwraca szczegółową kartę spółki wraz z wyliczonymi metrykami statystycznymi (Zmienność, Beta, Max Drawdown) i benchmarkiem sektora.
    /// </summary>
    [HttpGet("{ticker}")]
    public async Task<ActionResult<CompanyProfileResponseDto>> GetCompanyProfile(string ticker, CancellationToken ct)
    {
        var decodedTicker = Uri.UnescapeDataString(ticker);
        var company = await db.Companies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Ticker.ToLower() == decodedTicker.ToLower(), ct);

        if (company is null)
            return NotFound(new { Message = $"Nie znaleziono spółki o symbolu {decodedTicker}." });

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

        // Pobranie świec indeksu referencyjnego do wyliczenia współczynnika Beta
        string benchTicker = company.Currency == "PLN" ? "WIG20.WA" : "^GSPC";
        var benchEntity = await db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Ticker == benchTicker, ct);
        var benchCandles = benchEntity is not null
            ? await db.HistoricalCandles
                .AsNoTracking()
                .Where(h => h.CompanyId == benchEntity.Id && h.Date >= oneYearAgo)
                .OrderBy(h => h.Date)
                .ToListAsync(ct)
            : [];

        var riskMetrics = RiskStatisticsCalculator.Calculate(yearCandles, benchCandles);

        // Marża netto z ostatniego raportu
        var latestReport = await db.FinancialReports
            .AsNoTracking()
            .Where(r => r.CompanyId == company.Id)
            .OrderByDescending(r => r.ReportDate)
            .FirstOrDefaultAsync(ct);

        decimal? netMargin = latestReport is not null && latestReport.Revenue > 0
            ? Math.Round((latestReport.NetIncome / latestReport.Revenue) * 100m, 2)
            : null;

        // Wyliczenie średnich wskaźników wyceny dla całego sektora
        var sectorPeers = await db.Companies
            .AsNoTracking()
            .Where(c => !c.IsIndex && c.Sector == company.Sector)
            .ToListAsync(ct);

        var pePeers = sectorPeers.Where(p => p.PeRatio is > 0 and < 300).Select(p => p.PeRatio!.Value).ToList();
        var pbPeers = sectorPeers.Where(p => p.PbRatio is > 0 and < 200).Select(p => p.PbRatio!.Value).ToList();
        var evPeers = sectorPeers.Where(p => p.EvToEbitda is > 0 and < 200).Select(p => p.EvToEbitda!.Value).ToList();
        var divPeers = sectorPeers.Where(p => p.DividendYield is >= 0).Select(p => p.DividendYield!.Value).ToList();

        var benchmark = new SectorBenchmarkDto(
            Sector: company.Sector,
            PeerCount: sectorPeers.Count,
            AvgPeRatio: pePeers.Count > 0 ? Math.Round(pePeers.Average(), 2) : null,
            AvgPbRatio: pbPeers.Count > 0 ? Math.Round(pbPeers.Average(), 2) : null,
            AvgEvToEbitda: evPeers.Count > 0 ? Math.Round(evPeers.Average(), 2) : null,
            AvgDividendYield: divPeers.Count > 0 ? Math.Round(divPeers.Average(), 2) : null
        );

        return Ok(new CompanyProfileResponseDto(
            Ticker: company.Ticker,
            Name: company.Name,
            Sector: company.Sector,
            Currency: company.Currency,
            IsIndex: company.IsIndex,
            CurrentPrice: company.CurrentPrice,
            PreviousClose: company.PreviousClose,
            DailyOpen: company.DailyOpen,
            DailyHigh: company.DailyHigh,
            DailyLow: company.DailyLow,
            DailyChangePct: company.DailyChangePct,
            WeeklyChangePct: company.WeeklyChangePct,
            DailyVolume: company.DailyVolume,
            WeeklyVolume: company.WeeklyVolume,
            DailyTurnover: company.DailyTurnover,
            MarketCap: company.MarketCap,
            SharesOutstanding: company.SharesOutstanding,
            PeRatio: company.PeRatio,
            PbRatio: company.PbRatio,
            EvToEbitda: company.EvToEbitda,
            DividendYield: company.DividendYield,
            High52Week: high52,
            Low52Week: low52,
            Return1YPct: riskMetrics.Return1YPct,
            VolatilityPct: riskMetrics.VolatilityPct,
            Beta: riskMetrics.Beta,
            MaxDrawdownPct: riskMetrics.MaxDrawdownPct,
            NetMarginPct: netMargin,
            BenchmarkTicker: benchTicker,
            LastUpdated: company.LastUpdated,
            SectorBenchmark: benchmark
        ));
    }

    [HttpGet("{ticker}/chart")]
    public async Task<ActionResult<List<ChartPointDto>>> GetCompanyChart(
        string ticker,
        [FromQuery] string range = "1y",
        CancellationToken ct = default)
    {
        var decodedTicker = Uri.UnescapeDataString(ticker);
        var company = await db.Companies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Ticker.ToLower() == decodedTicker.ToLower(), ct);

        if (company is null)
            return NotFound();

        string normalizedRange = range.ToLowerInvariant();

        if (normalizedRange is "1d" or "5d")
        {
            int daysBack = normalizedRange == "1d" ? 2 : 7;
            var cutoff = DateTime.UtcNow.AddDays(-daysBack);

            var intraday = await db.IntradayQuotes
                .AsNoTracking()
                .Where(q => q.CompanyId == company.Id && q.Timestamp >= cutoff)
                .OrderBy(q => q.Timestamp)
                .ToListAsync(ct);

            if (normalizedRange == "1d" && intraday.Count > 0)
            {
                var latestDay = intraday.Last().Timestamp.Date;
                var latestDayPoints = intraday.Where(q => q.Timestamp.Date == latestDay).ToList();
                if (latestDayPoints.Count >= 3)
                    intraday = latestDayPoints;
            }

            if (intraday.Count > 0)
            {
                var points = intraday
                    .GroupBy(q => new DateTimeOffset(q.Timestamp, TimeSpan.Zero).ToUnixTimeSeconds())
                    .Select(g =>
                    {
                        var item = g.Last();
                        long unix = g.Key;
                        return new ChartPointDto(
                            TimeLabel: item.Timestamp.ToString("yyyy-MM-dd HH:mm"),
                            UnixTimestamp: unix,
                            Open: item.Price,
                            High: item.Price,
                            Low: item.Price,
                            Close: item.Price,
                            Volume: item.Volume
                        );
                    })
                    .OrderBy(x => x.UnixTimestamp)
                    .ToList();

                return Ok(points);
            }
        }

        var startDate = normalizedRange switch
        {
            "1d" => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-7)),
            "5d" => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-14)),
            "1m" => DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1)),
            "3m" => DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-3)),
            "1y" => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
            _ => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-5))
        };

        var candles = await db.HistoricalCandles
            .AsNoTracking()
            .Where(h => h.CompanyId == company.Id && h.Date >= startDate)
            .OrderBy(h => h.Date)
            .ToListAsync(ct);

        var candleDtos = candles.Select(c =>
        {
            var dtOffset = new DateTimeOffset(c.Date.Year, c.Date.Month, c.Date.Day, 0, 0, 0, TimeSpan.Zero);
            return new ChartPointDto(
                TimeLabel: c.Date.ToString("yyyy-MM-dd"),
                UnixTimestamp: dtOffset.ToUnixTimeSeconds(),
                Open: c.Open,
                High: c.High,
                Low: c.Low,
                Close: c.Close,
                Volume: c.Volume
            );
        }).ToList();

        return Ok(candleDtos);
    }

    [HttpGet("{ticker}/financials")]
    public async Task<ActionResult<List<FinancialReportItemDto>>> GetCompanyFinancials(
        string ticker,
        [FromQuery] string period = "Q",
        CancellationToken ct = default)
    {
        var decodedTicker = Uri.UnescapeDataString(ticker);
        var company = await db.Companies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Ticker.ToLower() == decodedTicker.ToLower(), ct);

        if (company is null)
            return NotFound();

        string normalizedPeriod = string.Equals(period, "FY", StringComparison.OrdinalIgnoreCase) ? "FY" : "Q";

        var reports = await db.FinancialReports
            .AsNoTracking()
            .Where(r => r.CompanyId == company.Id && r.PeriodType == normalizedPeriod)
            .OrderBy(r => r.ReportDate)
            .ToListAsync(ct);

        var result = new List<FinancialReportItemDto>();

        for (int i = 0; i < reports.Count; i++)
        {
            var curr = reports[i];

            var prevYearReport = normalizedPeriod == "FY"
                ? reports.FirstOrDefault(r => r.FiscalYear == curr.FiscalYear - 1)
                : reports.FirstOrDefault(r => r.FiscalYear == curr.FiscalYear - 1 && r.FiscalQuarter == curr.FiscalQuarter);

            if (prevYearReport is null && i > 0 && normalizedPeriod == "FY")
                prevYearReport = reports[i - 1];

            decimal? revYoY = prevYearReport is not null && prevYearReport.Revenue != 0
                ? Math.Round(((curr.Revenue - prevYearReport.Revenue) / Math.Abs(prevYearReport.Revenue)) * 100m, 2)
                : null;

            decimal? netIncYoY = prevYearReport is not null && prevYearReport.NetIncome != 0
                ? Math.Round(((curr.NetIncome - prevYearReport.NetIncome) / Math.Abs(prevYearReport.NetIncome)) * 100m, 2)
                : null;

            decimal? netMargin = curr.Revenue > 0
                ? Math.Round((curr.NetIncome / curr.Revenue) * 100m, 2)
                : null;

            decimal? debtToEquity = curr.TotalEquity > 0
                ? Math.Round(curr.TotalDebt / curr.TotalEquity, 2)
                : null;

            string label = normalizedPeriod == "Q"
                ? $"{curr.FiscalYear} Q{curr.FiscalQuarter ?? 1}"
                : $"FY {curr.FiscalYear}";

            result.Add(new FinancialReportItemDto(
                PeriodLabel: label,
                PeriodType: curr.PeriodType,
                FiscalYear: curr.FiscalYear,
                FiscalQuarter: curr.FiscalQuarter,
                ReportDate: curr.ReportDate,
                Revenue: curr.Revenue,
                RevenueYoYPct: revYoY,
                NetIncome: curr.NetIncome,
                NetIncomeYoYPct: netIncYoY,
                Ebitda: curr.Ebitda,
                TotalDebt: curr.TotalDebt,
                CashAndEquiv: curr.CashAndEquiv,
                TotalEquity: curr.TotalEquity,
                NetMarginPct: netMargin,
                DebtToEquityRatio: debtToEquity
            ));
        }

        return Ok(result);
    }
}