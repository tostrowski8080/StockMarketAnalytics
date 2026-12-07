using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;
using StockAnalytics.Api.Hubs;
using StockAnalytics.Api.Services;
using StockAnalytics.Api.Services.Providers;

namespace StockAnalytics.Api.Workers;

public class LiveMarketWorker(
    IServiceScopeFactory scopeFactory,
    IEnumerable<ILiveQuoteProvider> liveProviders,
    HistoricalDataManager historicalManager,
    IHubContext<MarketHub> hubContext,
    IOptions<MarketDataOptions> options,
    ILogger<LiveMarketWorker> logger) : BackgroundService
{
    private int _roundRobinIndex;
    private DateTime _lastRolloverUtc = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await historicalManager.InitializeOnStartupAsync(stoppingToken);

        int intervalSeconds = options.Value.PollingIntervalSeconds;
        logger.LogInformation("LiveMarketWorker uruchomiony.");

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            if (!historicalManager.IsSyncRunning && historicalManager.IsLiveFeedEnabled)
            {
                try
                {
                    await CollectLiveQuotesCycleAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogWarning("Błąd w cyklu LiveMarketWorker: {Message}", ex.Message);
                }
            }

            await timer.WaitForNextTickAsync(stoppingToken);
        }
    }

    private async Task CollectLiveQuotesCycleAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var companies = await db.Companies.OrderBy(c => c.Id).ToListAsync(ct);
        if (companies.Count == 0) return;

        string usProvider = historicalManager.LiveUsProvider;
        string plProvider = historicalManager.LivePlProvider;

        string GetSelectedProvider(Company c) => c.Currency == "PLN" ? plProvider : usProvider;

        var fetchedUpdates = new Dictionary<int, (Company Company, LiveQuoteFetchResult Result)>();
        var handledByBatch = new HashSet<int>();

        foreach (var batchProvider in liveProviders.Where(p => p.IsAvailable && p.SupportsBatch))
        {
            var targets = companies
                .Where(c =>
                {
                    var selected = GetSelectedProvider(c);
                    return (selected == "auto" || selected == batchProvider.ProviderName) &&
                           batchProvider.CanHandle(c);
                })
                .ToList();

            if (targets.Count == 0) continue;

            var fetched = await batchProvider.GetLiveQuotesAsync(targets.Select(c => c.Ticker), ct);
            foreach (var company in targets)
            {
                if (fetched.TryGetValue(company.Ticker, out var result))
                {
                    fetchedUpdates[company.Id] = (company, result);
                    handledByBatch.Add(company.Id);
                }
            }
        }

        var sequentialProviders = liveProviders.Where(p => p.IsAvailable && !p.SupportsBatch).ToList();
        var queueTargets = companies
            .Where(c =>
            {
                if (handledByBatch.Contains(c.Id)) return false;
                var selected = GetSelectedProvider(c);
                if (selected == "none") return false;
                if (selected == "auto") return sequentialProviders.Any(p => p.CanHandle(c));
                return sequentialProviders.Any(p => p.ProviderName == selected && p.CanHandle(c));
            })
            .ToList();

        if (queueTargets.Count > 0)
        {
            int batchSize = Math.Min(4, queueTargets.Count);
            var selectedTargets = Enumerable.Range(0, batchSize)
                .Select(i => queueTargets[(_roundRobinIndex + i) % queueTargets.Count])
                .ToList();

            foreach (var target in selectedTargets)
            {
                var selected = GetSelectedProvider(target);
                var chain = selected == "auto"
                    ? sequentialProviders.Where(p => p.CanHandle(target))
                    : sequentialProviders.Where(p => p.ProviderName == selected && p.CanHandle(target));

                foreach (var provider in chain)
                {
                    var fetched = await provider.GetLiveQuotesAsync([target.Ticker], ct);
                    if (fetched.TryGetValue(target.Ticker, out var result))
                    {
                        fetchedUpdates[target.Id] = (target, result);
                        break;
                    }
                }
            }

            _roundRobinIndex = (_roundRobinIndex + batchSize) % queueTargets.Count;
        }

        var updatedDtos = new List<LiveQuoteBroadcastDto>(fetchedUpdates.Count);

        if (fetchedUpdates.Count > 0)
        {
            var updatedIds = fetchedUpdates.Keys.ToList();
            var intradayCutoff = DateTime.UtcNow.AddDays(-7);
            var candleCutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-15));

            var reportsByCompany = (await db.FinancialReports
                    .AsNoTracking()
                    .Where(r => updatedIds.Contains(r.CompanyId))
                    .ToListAsync(ct))
                .GroupBy(r => r.CompanyId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var existingTimestampsByCompany = (await db.IntradayQuotes
                    .AsNoTracking()
                    .Where(q => updatedIds.Contains(q.CompanyId) && q.Timestamp >= intradayCutoff)
                    .Select(q => new { q.CompanyId, q.Timestamp })
                    .ToListAsync(ct))
                .GroupBy(q => q.CompanyId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Timestamp).ToHashSet());

            var candlesByCompany = (await db.HistoricalCandles
                    .AsNoTracking()
                    .Where(h => updatedIds.Contains(h.CompanyId) && h.Date >= candleCutoff)
                    .OrderByDescending(h => h.Date)
                    .ToListAsync(ct))
                .GroupBy(h => h.CompanyId)
                .ToDictionary(g => g.Key, g => g.Take(6).ToList());

            foreach (var (companyId, (company, result)) in fetchedUpdates)
            {
                var reports = reportsByCompany.GetValueOrDefault(companyId) ?? [];
                ValuationCalculator.ApplyLiveQuoteToCompany(company, result.Quote, reports);

                if (!existingTimestampsByCompany.TryGetValue(companyId, out var existingTimestamps))
                {
                    existingTimestamps = [];
                    existingTimestampsByCompany[companyId] = existingTimestamps;
                }

                if (result.IntradayPoints.Count > 0)
                {
                    var newPoints = result.IntradayPoints
                        .Where(p => existingTimestamps.Add(p.TimestampUtc))
                        .Select(p => new IntradayQuote
                        {
                            CompanyId = companyId,
                            Timestamp = p.TimestampUtc,
                            Price = p.Price,
                            Volume = p.Volume
                        })
                        .ToList();

                    if (newPoints.Count > 0)
                        await db.IntradayQuotes.AddRangeAsync(newPoints, ct);
                }
                else
                {
                    var minuteTs = new DateTime(
                        result.Quote.TimestampUtc.Year, result.Quote.TimestampUtc.Month, result.Quote.TimestampUtc.Day,
                        result.Quote.TimestampUtc.Hour, result.Quote.TimestampUtc.Minute, 0, DateTimeKind.Utc);

                    if (existingTimestamps.Add(minuteTs))
                    {
                        await db.IntradayQuotes.AddAsync(new IntradayQuote
                        {
                            CompanyId = companyId,
                            Timestamp = minuteTs,
                            Price = result.Quote.CurrentPrice,
                            Volume = result.Quote.DailyVolume
                        }, ct);
                    }
                }

                ValuationCalculator.UpdateWeeklyMetrics(company, candlesByCompany.GetValueOrDefault(companyId) ?? []);
                updatedDtos.Add(MapToBroadcastDto(company));
            }
        }

        if ((DateTime.UtcNow - _lastRolloverUtc).TotalHours >= 1)
        {
            foreach (var company in companies)
                await ValuationCalculator.RolloverIntradayToHistoricalCandlesAsync(db, company.Id, ct);

            _lastRolloverUtc = DateTime.UtcNow;
        }

        if (updatedDtos.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            await hubContext.Clients.All.SendAsync("MarketQuotesUpdated", updatedDtos, ct);
        }
    }

    private static LiveQuoteBroadcastDto MapToBroadcastDto(Company c) => new(
        c.Ticker, c.Name, c.Currency, c.IsIndex, c.CurrentPrice,
        c.DailyChangePct, c.WeeklyChangePct, c.DailyVolume, c.DailyTurnover, c.PeRatio, c.LastUpdated);
}