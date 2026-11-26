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
            if (!historicalManager.IsSyncRunning)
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

        var updatedDtos = new List<LiveQuoteBroadcastDto>();
        var handledByBatch = new HashSet<int>();

        foreach (var batchProvider in liveProviders.Where(p => p.IsAvailable && p.SupportsBatch))
        {
            var targets = companies.Where(batchProvider.CanHandle).ToList();
            if (targets.Count == 0) continue;

            var fetched = await batchProvider.GetLiveQuotesAsync(targets.Select(c => c.Ticker), ct);
            foreach (var company in targets)
            {
                if (fetched.TryGetValue(company.Ticker, out var result))
                {
                    await ProcessAndSaveLiveQuoteAsync(db, company, result, ct);
                    updatedDtos.Add(MapToBroadcastDto(company));
                    handledByBatch.Add(company.Id);
                }
            }
        }

        var sequentialProviders = liveProviders.Where(p => p.IsAvailable && !p.SupportsBatch).ToList();
        var queueTargets = companies.Where(c => !handledByBatch.Contains(c.Id)).ToList();

        if (sequentialProviders.Count > 0 && queueTargets.Count > 0)
        {
            int batchSize = Math.Min(4, queueTargets.Count);
            var selectedTargets = Enumerable.Range(0, batchSize)
                .Select(i => queueTargets[(_roundRobinIndex + i) % queueTargets.Count])
                .ToList();

            var remaining = new List<Company>(selectedTargets);
            foreach (var provider in sequentialProviders)
            {
                if (remaining.Count == 0) break;
                var eligible = remaining.Where(provider.CanHandle).ToList();
                if (eligible.Count == 0) continue;

                var fetched = await provider.GetLiveQuotesAsync(eligible.Select(c => c.Ticker), ct);
                foreach (var target in eligible)
                {
                    if (fetched.TryGetValue(target.Ticker, out var result))
                    {
                        await ProcessAndSaveLiveQuoteAsync(db, target, result, ct);
                        updatedDtos.Add(MapToBroadcastDto(target));
                        remaining.Remove(target);
                    }
                }
            }

            _roundRobinIndex = (_roundRobinIndex + batchSize) % queueTargets.Count;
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

    private static async Task ProcessAndSaveLiveQuoteAsync(
            AppDbContext db, Company company, LiveQuoteFetchResult result, CancellationToken ct)
    {
        var reports = await db.FinancialReports.Where(r => r.CompanyId == company.Id).ToListAsync(ct);
        ValuationCalculator.ApplyLiveQuoteToCompany(company, result.Quote, reports);

        var existingTimestamps = await db.IntradayQuotes
            .Where(q => q.CompanyId == company.Id)
            .Select(q => q.Timestamp)
            .ToHashSetAsync(ct);

        if (result.IntradayPoints.Count > 0)
        {
            var newPoints = result.IntradayPoints
                .Where(p => existingTimestamps.Add(p.TimestampUtc))
                .Select(p => new IntradayQuote
                {
                    CompanyId = company.Id,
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
                    CompanyId = company.Id,
                    Timestamp = minuteTs,
                    Price = result.Quote.CurrentPrice,
                    Volume = result.Quote.DailyVolume
                }, ct);
            }
        }

        await ValuationCalculator.UpdateWeeklyMetricsAsync(db, company, ct);
    }

    private static LiveQuoteBroadcastDto MapToBroadcastDto(Company c) => new(
        c.Ticker, c.Name, c.Currency, c.IsIndex, c.CurrentPrice,
        c.DailyChangePct, c.WeeklyChangePct, c.DailyVolume, c.DailyTurnover, c.PeRatio, c.LastUpdated);
}