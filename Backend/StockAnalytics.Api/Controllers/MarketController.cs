using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Entities;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/market")]
public class MarketController(AppDbContext db) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<MarketOverviewResponseDto>> GetMarketOverview(CancellationToken ct)
    {
        var allEntities = await db.Companies.AsNoTracking().ToListAsync(ct);

        var indices = allEntities.Where(c => c.IsIndex).OrderBy(c => c.Id).ToList();
        var stocks = allEntities.Where(c => !c.IsIndex).ToList();

        // Pobieramy ostatnie 24 punkty Intraday (lub świece dzienne jako fallback) dla mini-wykresów indeksów
        var indexIds = indices.Select(i => i.Id).ToList();
        var recentIntraday = await db.IntradayQuotes
            .AsNoTracking()
            .Where(q => indexIds.Contains(q.CompanyId))
            .OrderByDescending(q => q.Timestamp)
            .Take(300)
            .ToListAsync(ct);

        var indexCards = new List<IndexCardDto>();
        foreach (var idx in indices)
        {
            var points = recentIntraday
                .Where(q => q.CompanyId == idx.Id)
                .OrderBy(q => q.Timestamp)
                .TakeLast(30)
                .Select(q => new SparklinePointDto(q.Timestamp.ToString("HH:mm"), q.Price))
                .ToList();

            if (points.Count < 2)
            {
                var candles = await db.HistoricalCandles
                    .AsNoTracking()
                    .Where(h => h.CompanyId == idx.Id)
                    .OrderByDescending(h => h.Date)
                    .Take(15)
                    .ToListAsync(ct);

                points = candles
                    .OrderBy(c => c.Date)
                    .Select(c => new SparklinePointDto(c.Date.ToString("MM-dd"), c.Close))
                    .ToList();
            }

            indexCards.Add(new IndexCardDto(
                Ticker: idx.Ticker,
                Name: idx.Name,
                Currency: idx.Currency,
                CurrentPrice: idx.CurrentPrice,
                DailyChangePct: idx.DailyChangePct,
                DailyHigh: idx.DailyHigh,
                DailyLow: idx.DailyLow,
                Sparkline: points
            ));
        }

        // Szerokość rynku (Market Breadth)
        var breadth = new MarketBreadthDto(
            Advancing: stocks.Count(s => s.DailyChangePct > 0.01m),
            Declining: stocks.Count(s => s.DailyChangePct < -0.01m),
            Unchanged: stocks.Count(s => s.DailyChangePct >= -0.01m && s.DailyChangePct <= 0.01m),
            TotalCompanies: stocks.Count
        );

        // Rozkład obrotów w podziale na waluty rynków (USD oraz PLN)
        var sectorTurnoverUsd = CalculateSectorTurnover(stocks.Where(s => s.Currency == "USD").ToList(), "USD");
        var sectorTurnoverPln = CalculateSectorTurnover(stocks.Where(s => s.Currency == "PLN").ToList(), "PLN");

        var topTurnoverLeaders = stocks
            .OrderByDescending(s => s.DailyTurnover)
            .Take(8)
            .Select(s => MapToRankingItem(s, "1d"))
            .ToList();

        return Ok(new MarketOverviewResponseDto(
            ServerTimeUtc: DateTime.UtcNow,
            Indices: indexCards,
            Breadth: breadth,
            SectorTurnoverUsd: sectorTurnoverUsd,
            SectorTurnoverPln: sectorTurnoverPln,
            TopTurnoverLeaders: topTurnoverLeaders
        ));
    }

    [HttpGet("rankings")]
    public async Task<ActionResult<MarketRankingsResponseDto>> GetRankings(
        [FromQuery] string period = "1d",
        [FromQuery] string market = "ALL",
        [FromQuery] int limit = 15,
        CancellationToken ct = default)
    {
        var query = db.Companies.AsNoTracking().Where(c => !c.IsIndex);

        if (string.Equals(market, "US", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.Currency == "USD");
        else if (string.Equals(market, "PL", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.Currency == "PLN");

        var stocks = await query.ToListAsync(ct);
        bool isWeekly = string.Equals(period, "1w", StringComparison.OrdinalIgnoreCase);

        var mapped = stocks.Select(s => MapToRankingItem(s, isWeekly ? "1w" : "1d")).ToList();

        var topGainers = mapped
            .OrderByDescending(x => x.ChangePct)
            .Take(limit)
            .ToList();

        var topLosers = mapped
            .OrderBy(x => x.ChangePct)
            .Take(limit)
            .ToList();

        var mostActive = mapped
            .OrderByDescending(x => x.Volume)
            .ThenByDescending(x => x.Turnover)
            .Take(limit)
            .ToList();

        return Ok(new MarketRankingsResponseDto(
            Period: isWeekly ? "1w" : "1d",
            Market: market.ToUpperInvariant(),
            TopGainers: topGainers,
            TopLosers: topLosers,
            MostActive: mostActive
        ));
    }

    private static List<SectorTurnoverDto> CalculateSectorTurnover(List<Company> stocks, string currency)
    {
        decimal totalMarketTurnover = stocks.Sum(s => s.DailyTurnover);

        return stocks
            .GroupBy(s => s.Sector)
            .Select(g =>
            {
                decimal sectorTurn = g.Sum(x => x.DailyTurnover);
                decimal sharePct = totalMarketTurnover > 0
                    ? Math.Round((sectorTurn / totalMarketTurnover) * 100m, 2)
                    : 0m;

                return new SectorTurnoverDto(
                    Sector: g.Key,
                    Currency: currency,
                    TotalTurnover: sectorTurn,
                    SharePct: sharePct,
                    CompaniesCount: g.Count(),
                    AvgChangePct: Math.Round(g.Average(x => x.DailyChangePct), 2)
                );
            })
            .OrderByDescending(x => x.TotalTurnover)
            .ToList();
    }

    private static RankingItemDto MapToRankingItem(Company c, string period)
    {
        bool isWeekly = period == "1w";
        decimal change = isWeekly ? c.WeeklyChangePct : c.DailyChangePct;
        long vol = isWeekly && c.WeeklyVolume > 0 ? c.WeeklyVolume : c.DailyVolume;
        decimal turnover = isWeekly && c.WeeklyVolume > 0
            ? Math.Round(c.CurrentPrice * c.WeeklyVolume, 2)
            : c.DailyTurnover;

        return new RankingItemDto(
            Ticker: c.Ticker,
            Name: c.Name,
            Sector: c.Sector,
            Currency: c.Currency,
            CurrentPrice: c.CurrentPrice,
            ChangePct: change,
            Volume: vol,
            Turnover: turnover,
            PeRatio: c.PeRatio
        );
    }
}