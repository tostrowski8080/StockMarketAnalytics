using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/comparison")]
public class ComparisonController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ComparisonResponseDto>> CompareCompanies(
        [FromQuery] string tickers = "AAPL,MSFT,NVDA",
        [FromQuery] string range = "1y",
        [FromQuery] string financialPeriod = "FY",
        CancellationToken ct = default)
    {
        var tickerList = tickers
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Uri.UnescapeDataString)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToList();

        if (tickerList.Count == 0)
            return BadRequest(new { Message = "Podaj przynajmniej jeden ticker w parametrze tickers." });

        var lowerTickers = tickerList.Select(t => t.ToLowerInvariant()).ToList();

        var companies = await db.Companies
            .AsNoTracking()
            .Where(c => lowerTickers.Contains(c.Ticker.ToLower()))
            .ToListAsync(ct);

        if (companies.Count == 0)
            return NotFound(new { Message = "Nie znaleziono wybranych spółek w bazie danych." });

        var startDate = range.ToLowerInvariant() switch
        {
            "1m" => DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1)),
            "3m" => DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-3)),
            "1y" => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
            _ => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-5))
        };

        var companyIds = companies.Select(c => c.Id).ToList();

        // 1. Pobieranie świec historycznych i normalizacja do wspólnej skali procentowej (0% w punkcie startowym)
        var candles = await db.HistoricalCandles
            .AsNoTracking()
            .Where(h => companyIds.Contains(h.CompanyId) && h.Date >= startDate)
            .OrderBy(h => h.Date)
            .ToListAsync(ct);

        var candlesByCompany = candles
            .GroupBy(c => c.CompanyId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Date).ToList());

        var basePrices = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var periodReturns = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        foreach (var comp in companies)
        {
            if (candlesByCompany.TryGetValue(comp.Id, out var compCandles) && compCandles.Count > 0)
            {
                decimal firstClose = compCandles.First().Close;
                decimal lastClose = compCandles.Last().Close;
                basePrices[comp.Ticker] = firstClose;
                periodReturns[comp.Ticker] = firstClose > 0
                    ? Math.Round(((lastClose - firstClose) / firstClose) * 100m, 2)
                    : 0m;
            }
            else
            {
                basePrices[comp.Ticker] = comp.CurrentPrice;
                periodReturns[comp.Ticker] = comp.DailyChangePct;
            }
        }

        var allDates = candles.Select(c => c.Date).Distinct().OrderBy(d => d).ToList();
        var lastKnownReturn = companies.ToDictionary(c => c.Ticker, _ => 0m, StringComparer.OrdinalIgnoreCase);

        var normalizedPriceSeries = new List<Dictionary<string, object>>();
        foreach (var date in allDates)
        {
            var row = new Dictionary<string, object>
            {
                ["date"] = date.ToString("yyyy-MM-dd")
            };

            foreach (var comp in companies)
            {
                if (candlesByCompany.TryGetValue(comp.Id, out var list))
                {
                    var candleOnDate = list.FirstOrDefault(x => x.Date == date);
                    if (candleOnDate is not null && basePrices[comp.Ticker] > 0)
                    {
                        decimal retPct = Math.Round(((candleOnDate.Close - basePrices[comp.Ticker]) / basePrices[comp.Ticker]) * 100m, 2);
                        lastKnownReturn[comp.Ticker] = retPct;
                    }
                }
                row[comp.Ticker] = lastKnownReturn[comp.Ticker];
            }

            normalizedPriceSeries.Add(row);
        }

        // 2. Zestawienie sprawozdań finansowych wybranych spółek na wspólnej osi czasu (Q lub FY)
        string normPeriod = string.Equals(financialPeriod, "Q", StringComparison.OrdinalIgnoreCase) ? "Q" : "FY";
        var reports = await db.FinancialReports
            .AsNoTracking()
            .Where(r => companyIds.Contains(r.CompanyId) && r.PeriodType == normPeriod)
            .OrderBy(r => r.FiscalYear)
            .ThenBy(r => r.FiscalQuarter)
            .ToListAsync(ct);

        var companyById = companies.ToDictionary(c => c.Id);

        var groupedPeriods = reports
            .GroupBy(r => normPeriod == "Q" ? $"{r.FiscalYear} Q{r.FiscalQuarter ?? 1}" : $"FY {r.FiscalYear}")
            .OrderBy(g => g.Key)
            .TakeLast(8)
            .ToList();

        var financialSeries = new List<Dictionary<string, object>>();
        foreach (var grp in groupedPeriods)
        {
            var row = new Dictionary<string, object>
            {
                ["period"] = grp.Key
            };

            foreach (var rep in grp)
            {
                if (!companyById.TryGetValue(rep.CompanyId, out var comp))
                    continue;

                // Kwoty wyrażone w milionach (M) dla czytelności wspólnego wykresu
                row[$"{comp.Ticker}_revenue"] = Math.Round(rep.Revenue / 1_000_000m, 2);
                row[$"{comp.Ticker}_netIncome"] = Math.Round(rep.NetIncome / 1_000_000m, 2);
                row[$"{comp.Ticker}_ebitda"] = Math.Round(rep.Ebitda / 1_000_000m, 2);
                row[$"{comp.Ticker}_debt"] = Math.Round(rep.TotalDebt / 1_000_000m, 2);
                row[$"{comp.Ticker}_netMargin"] = rep.Revenue > 0
                    ? Math.Round((rep.NetIncome / rep.Revenue) * 100m, 2)
                    : 0m;
            }

            financialSeries.Add(row);
        }

        var metaDtos = companies.Select(c => new ComparisonCompanyMetaDto(
            Ticker: c.Ticker,
            Name: c.Name,
            Sector: c.Sector,
            Currency: c.Currency,
            CurrentPrice: c.CurrentPrice,
            DailyChangePct: c.DailyChangePct,
            PeriodReturnPct: periodReturns.GetValueOrDefault(c.Ticker, 0m),
            MarketCap: c.MarketCap,
            PeRatio: c.PeRatio,
            PbRatio: c.PbRatio,
            EvToEbitda: c.EvToEbitda,
            DividendYield: c.DividendYield
        )).ToList();

        return Ok(new ComparisonResponseDto(
            Range: range,
            FinancialPeriod: normPeriod,
            Companies: metaDtos,
            NormalizedPriceSeries: normalizedPriceSeries,
            FinancialSeries: financialSeries
        ));
    }
}