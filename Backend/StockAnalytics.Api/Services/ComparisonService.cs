using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Dtos;

namespace StockAnalytics.Api.Services;

public interface IComparisonService
{
    Task<ComparisonResponseDto> CompareCompaniesAsync(
        string tickers, string range, string financialPeriod, CancellationToken ct = default);
}

public class ComparisonService(AppDbContext db) : IComparisonService
{
    public async Task<ComparisonResponseDto> CompareCompaniesAsync(
        string tickers, string range, string financialPeriod, CancellationToken ct = default)
    {
        var tickerList = tickers
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Uri.UnescapeDataString)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToList();

        if (tickerList.Count == 0)
            throw new ArgumentException("Podaj przynajmniej jeden ticker w parametrze tickers.");

        var lowerTickers = tickerList.Select(t => t.ToLowerInvariant()).ToList();
        var companies = await db.Companies
            .AsNoTracking()
            .Where(c => lowerTickers.Contains(c.Ticker.ToLower()))
            .ToListAsync(ct);

        if (companies.Count == 0)
            throw new KeyNotFoundException("Nie znaleziono wybranych spółek w bazie danych.");

        var startDate = range.ToLowerInvariant() switch
        {
            "1m" => DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1)),
            "3m" => DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-3)),
            "1y" => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
            _ => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-5))
        };

        var benchmarks = await db.Companies
         .AsNoTracking()
         .Where(c => c.Ticker == AppConstants.Benchmarks.Us || c.Ticker == AppConstants.Benchmarks.Eu)
         .ToListAsync(ct);

        int sp500Id = benchmarks.FirstOrDefault(b => b.Ticker == AppConstants.Benchmarks.Us)?.Id ?? 0;
        int euId = benchmarks.FirstOrDefault(b => b.Ticker == AppConstants.Benchmarks.Eu)?.Id ?? 0;

        var selectedIdsSet = companies.Select(c => c.Id).ToHashSet();
        var allIds = selectedIdsSet.Union([sp500Id, euId]).ToList();

        var candles = await db.HistoricalCandles
            .AsNoTracking()
            .Where(h => allIds.Contains(h.CompanyId) && h.Date >= startDate)
            .OrderBy(h => h.Date)
            .ToListAsync(ct);

        var candlesByCompany = candles.GroupBy(c => c.CompanyId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Date).ToList());
        var sp500Candles = candlesByCompany.GetValueOrDefault(sp500Id) ?? [];
        var euCandles = candlesByCompany.GetValueOrDefault(euId) ?? [];

        var basePrices = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var periodReturns = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var riskByTicker = new Dictionary<string, CompanyRiskMetrics>(StringComparer.OrdinalIgnoreCase);

        foreach (var comp in companies)
        {
            var compCandles = candlesByCompany.GetValueOrDefault(comp.Id) ?? [];
            riskByTicker[comp.Ticker] = RiskStatisticsCalculator.Calculate(
             compCandles, comp.Currency is "PLN" or "EUR" ? euCandles : sp500Candles);

            if (compCandles.Count > 0)
            {
                decimal first = compCandles.First().Close;
                decimal last = compCandles.Last().Close;
                basePrices[comp.Ticker] = first;
                periodReturns[comp.Ticker] = first > 0 ? Math.Round(((last - first) / first) * 100m, 2) : 0m;
            }
            else
            {
                basePrices[comp.Ticker] = comp.CurrentPrice;
                periodReturns[comp.Ticker] = comp.DailyChangePct;
            }
        }

        var allDates = candles.Where(c => selectedIdsSet.Contains(c.CompanyId)).Select(c => c.Date).Distinct().OrderBy(d => d).ToList();
        var lastKnownReturn = companies.ToDictionary(c => c.Ticker, _ => 0m, StringComparer.OrdinalIgnoreCase);

        var normalizedPriceSeries = new List<Dictionary<string, object>>(allDates.Count);
        var indexed100PriceSeries = new List<Dictionary<string, object>>(allDates.Count);

        foreach (var date in allDates)
        {
            var row0 = new Dictionary<string, object> { ["date"] = date.ToString("yyyy-MM-dd") };
            var row100 = new Dictionary<string, object> { ["date"] = date.ToString("yyyy-MM-dd") };

            foreach (var comp in companies)
            {
                if (candlesByCompany.TryGetValue(comp.Id, out var list))
                {
                    var candleOnDate = list.FirstOrDefault(x => x.Date == date);
                    if (candleOnDate is not null && basePrices[comp.Ticker] > 0)
                    {
                        lastKnownReturn[comp.Ticker] = Math.Round(((candleOnDate.Close - basePrices[comp.Ticker]) / basePrices[comp.Ticker]) * 100m, 2);
                    }
                }
                row0[comp.Ticker] = lastKnownReturn[comp.Ticker];
                row100[comp.Ticker] = Math.Round(100m + lastKnownReturn[comp.Ticker], 2);
            }

            normalizedPriceSeries.Add(row0);
            indexed100PriceSeries.Add(row100);
        }

        string normPeriod = string.Equals(financialPeriod, AppConstants.Periods.Quarterly, StringComparison.OrdinalIgnoreCase)
            ? AppConstants.Periods.Quarterly
            : AppConstants.Periods.Annual;

        var reports = await db.FinancialReports
            .AsNoTracking()
            .Where(r => selectedIdsSet.Contains(r.CompanyId) && r.PeriodType == normPeriod)
            .OrderBy(r => r.FiscalYear)
            .ThenBy(r => r.FiscalQuarter)
            .ToListAsync(ct);

        var companyById = companies.ToDictionary(c => c.Id);
        var financialSeries = reports
            .GroupBy(r => normPeriod == AppConstants.Periods.Quarterly ? $"{r.FiscalYear} Q{r.FiscalQuarter ?? 1}" : $"FY {r.FiscalYear}")
            .OrderBy(g => g.Key)
            .TakeLast(8)
            .Select(grp =>
            {
                var row = new Dictionary<string, object> { ["period"] = grp.Key };
                foreach (var rep in grp)
                {
                    if (!companyById.TryGetValue(rep.CompanyId, out var comp)) continue;
                    row[$"{comp.Ticker}_revenue"] = Math.Round(rep.Revenue / 1_000_000m, 2);
                    row[$"{comp.Ticker}_netIncome"] = Math.Round(rep.NetIncome / 1_000_000m, 2);
                    row[$"{comp.Ticker}_ebitda"] = Math.Round(rep.Ebitda / 1_000_000m, 2);
                    row[$"{comp.Ticker}_debt"] = Math.Round(rep.TotalDebt / 1_000_000m, 2);
                    row[$"{comp.Ticker}_netMargin"] = rep.Revenue > 0 ? Math.Round((rep.NetIncome / rep.Revenue) * 100m, 2) : 0m;
                }
                return row;
            })
            .ToList();

        var latestReportByComp = reports.GroupBy(r => r.CompanyId).ToDictionary(g => g.Key, g => g.Last());

        var metaDtos = companies.Select(c =>
        {
            var risk = riskByTicker.GetValueOrDefault(c.Ticker, new CompanyRiskMetrics(0m, 0m, 1m, 0m));
            decimal? netMargin = latestReportByComp.TryGetValue(c.Id, out var lr) && lr.Revenue > 0
                ? Math.Round((lr.NetIncome / lr.Revenue) * 100m, 2)
                : null;

            return new ComparisonCompanyMetaDto(
                c.Ticker, c.Name, c.Sector, c.Currency, c.CurrentPrice, c.DailyChangePct,
                periodReturns.GetValueOrDefault(c.Ticker, 0m), c.MarketCap,
                c.PeRatio, c.PbRatio, c.EvToEbitda, c.DividendYield,
                netMargin, risk.VolatilityPct, risk.Beta, risk.MaxDrawdownPct);
        }).ToList();

        return new ComparisonResponseDto(
            range, normPeriod, metaDtos, normalizedPriceSeries, indexed100PriceSeries, financialSeries);
    }
}