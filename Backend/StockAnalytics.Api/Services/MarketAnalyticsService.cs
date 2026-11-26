using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services;

public interface IMarketAnalyticsService
{
    Task<MarketOverviewResponseDto> GetMarketOverviewAsync(CancellationToken ct = default);
    Task<MarketRankingsResponseDto> GetRankingsAsync(string period, string market, int limit, CancellationToken ct = default);
}

public class MarketAnalyticsService(AppDbContext db) : IMarketAnalyticsService
{
    public async Task<MarketOverviewResponseDto> GetMarketOverviewAsync(CancellationToken ct = default)
    {
        var allEntities = await db.Companies.AsNoTracking().ToListAsync(ct);
        var indices = allEntities.Where(c => c.IsIndex).OrderBy(c => c.Id).ToList();
        var stocks = allEntities.Where(c => !c.IsIndex).ToList();

        var indexIds = indices.Select(i => i.Id).ToList();
        var recentIntraday = await db.IntradayQuotes
            .AsNoTracking()
            .Where(q => indexIds.Contains(q.CompanyId))
            .OrderByDescending(q => q.Timestamp)
            .Take(300)
            .ToListAsync(ct);

        var indexCards = new List<IndexCardDto>(indices.Count);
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
                idx.Ticker, idx.Name, idx.Currency, idx.CurrentPrice,
                idx.DailyChangePct, idx.DailyHigh, idx.DailyLow, points));
        }

        var breadth = new MarketBreadthDto(
            Advancing: stocks.Count(s => s.DailyChangePct > 0.01m),
            Declining: stocks.Count(s => s.DailyChangePct < -0.01m),
            Unchanged: stocks.Count(s => s.DailyChangePct >= -0.01m && s.DailyChangePct <= 0.01m),
            TotalCompanies: stocks.Count
        );

        return new MarketOverviewResponseDto(
            ServerTimeUtc: DateTime.UtcNow,
            Indices: indexCards,
            Breadth: breadth,
            SectorTurnoverUsd: CalculateSectorTurnover(stocks.Where(s => s.Currency == "USD").ToList(), "USD"),
            SectorTurnoverPln: CalculateSectorTurnover(stocks.Where(s => s.Currency == "PLN").ToList(), "PLN"),
            TopTurnoverLeaders: stocks
                .OrderByDescending(s => s.DailyTurnover)
                .Take(8)
                .Select(s => MapToRankingItem(s, false))
                .ToList()
        );
    }

    public async Task<MarketRankingsResponseDto> GetRankingsAsync(
        string period, string market, int limit, CancellationToken ct = default)
    {
        var query = db.Companies.AsNoTracking().Where(c => !c.IsIndex);

        if (string.Equals(market, "US", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.Currency == "USD");
        else if (string.Equals(market, "PL", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.Currency == "PLN");

        var stocks = await query.ToListAsync(ct);
        bool isWeekly = string.Equals(period, "1w", StringComparison.OrdinalIgnoreCase);
        var mapped = stocks.Select(s => MapToRankingItem(s, isWeekly)).ToList();

        return new MarketRankingsResponseDto(
            Period: isWeekly ? "1w" : "1d",
            Market: market.ToUpperInvariant(),
            TopGainers: mapped.OrderByDescending(x => x.ChangePct).Take(limit).ToList(),
            TopLosers: mapped.OrderBy(x => x.ChangePct).Take(limit).ToList(),
            MostActive: mapped.OrderByDescending(x => x.Volume).ThenByDescending(x => x.Turnover).Take(limit).ToList()
        );
    }

    private static List<SectorTurnoverDto> CalculateSectorTurnover(List<Company> stocks, string currency)
    {
        decimal totalTurnover = stocks.Sum(s => s.DailyTurnover);

        return stocks
            .GroupBy(s => s.Sector)
            .Select(g =>
            {
                decimal sectorTurn = g.Sum(x => x.DailyTurnover);
                decimal sharePct = totalTurnover > 0 ? Math.Round((sectorTurn / totalTurnover) * 100m, 2) : 0m;
                return new SectorTurnoverDto(g.Key, currency, sectorTurn, sharePct, g.Count(), Math.Round(g.Average(x => x.DailyChangePct), 2));
            })
            .OrderByDescending(x => x.TotalTurnover)
            .ToList();
    }

    private static RankingItemDto MapToRankingItem(Company c, bool isWeekly)
    {
        decimal change = isWeekly ? c.WeeklyChangePct : c.DailyChangePct;
        long vol = isWeekly && c.WeeklyVolume > 0 ? c.WeeklyVolume : c.DailyVolume;
        decimal turnover = isWeekly && c.WeeklyVolume > 0 ? Math.Round(c.CurrentPrice * c.WeeklyVolume, 2) : c.DailyTurnover;

        return new RankingItemDto(c.Ticker, c.Name, c.Sector, c.Currency, c.CurrentPrice, change, vol, turnover, c.PeRatio);
    }
}