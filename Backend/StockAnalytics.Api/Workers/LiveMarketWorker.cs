using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Entities;
using StockAnalytics.Api.Hubs;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Workers;

public class LiveMarketWorker(
    IServiceScopeFactory scopeFactory,
    YahooFinanceService yahooService,
    AlpacaMarketService alpacaService,
    HistoricalDataManager historicalManager,
    IHubContext<MarketHub> hubContext,
    IConfiguration configuration,
    ILogger<LiveMarketWorker> logger) : BackgroundService
{
    private int _roundRobinIndex = 0;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 1. Sprawdzenie wybranego trybu inicjalizacji przy starcie ("FromFile", "FromApiIfEmpty", "None")
        await historicalManager.InitializeOnStartupAsync(stoppingToken);

        int intervalSeconds = configuration.GetValue<int>("MarketData:PollingIntervalSeconds", 12);
        logger.LogInformation("LiveMarketWorker uruchomiony (interwał pętli: {Sec}s, Alpaca skonfigurowana: {Alpaca}).",
            intervalSeconds, alpacaService.IsConfigured);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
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

            await timer.WaitForNextTickAsync(stoppingToken);
        }
    }

    private async Task CollectLiveQuotesCycleAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var companies = await db.Companies.OrderBy(c => c.Id).ToListAsync(ct);
        if (companies.Count == 0)
            return;

        var updatedDtos = new List<LiveQuoteBroadcastDto>();

        // A. TRYB REAL-TIME AMERICAN: Jeśli skonfigurowano klucze Alpaca, pobierz wszystkie spółki USA w 1 zapytaniu paczkowym
        if (alpacaService.IsConfigured)
        {
            var usCompanies = companies.Where(c => !c.IsIndex && c.Currency == "USD").ToList();
            var snapshots = await alpacaService.GetBatchSnapshotsAsync(usCompanies.Select(c => c.Ticker), ct);

            foreach (var company in usCompanies)
            {
                if (snapshots.TryGetValue(company.Ticker, out var quote))
                {
                    await ProcessAndSaveLiveQuoteAsync(db, company, quote, [], ct);
                    updatedDtos.Add(MapToBroadcastDto(company));
                }
            }
        }

        // B. TRYB REAL-TIME POLISH + INDEKSY (+ USA, jeśli brak kluczy Alpaca):
        // Pobieramy w kolejce Round-Robin po 5 podmiotów na cykl z Yahoo Finance, aby odświeżać płynnie i bez blokad IP
        var queueTargets = alpacaService.IsConfigured
            ? companies.Where(c => c.IsIndex || c.Currency == "PLN").ToList()
            : companies;

        int batchSize = Math.Min(5, queueTargets.Count);
        for (int i = 0; i < batchSize; i++)
        {
            var target = queueTargets[(_roundRobinIndex + i) % queueTargets.Count];
            var (quote, todayPoints) = await yahooService.GetLiveQuoteAndIntradayAsync(target.Ticker, ct);

            if (quote is not null)
            {
                await ProcessAndSaveLiveQuoteAsync(db, target, quote, todayPoints, ct);
                updatedDtos.Add(MapToBroadcastDto(target));
            }
        }

        _roundRobinIndex = (_roundRobinIndex + batchSize) % Math.Max(1, queueTargets.Count);

        if (updatedDtos.Count > 0)
        {
            await db.SaveChangesAsync(ct);

            // Wypchnięcie zaktualizowanych kursów na żywo przez WebSocket (SignalR) do wszystkich otwartych przeglądarek
            await hubContext.Clients.All.SendAsync("MarketQuotesUpdated", updatedDtos, ct);
        }
    }

    private static async Task ProcessAndSaveLiveQuoteAsync(
        AppDbContext db,
        Company company,
        LiveQuoteData quote,
        List<IntradayPointData> todayPoints,
        CancellationToken ct)
    {
        var reports = await db.FinancialReports
            .Where(r => r.CompanyId == company.Id)
            .ToListAsync(ct);

        ValuationCalculator.ApplyLiveQuoteToCompany(company, quote, reports);

        // Dopisanie nowych punktów z dzisiejszej sesji do tabeli IntradayQuotes
        var existingTimestamps = await db.IntradayQuotes
            .Where(q => q.CompanyId == company.Id && q.Timestamp >= DateTime.UtcNow.AddDays(-2))
            .Select(q => q.Timestamp)
            .ToHashSetAsync(ct);

        if (todayPoints.Count > 0)
        {
            var newPoints = todayPoints
                .Where(p => !existingTimestamps.Contains(p.TimestampUtc))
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
            // Zaokrąglenie znacznika czasu do minuty dla pojedynczego ticku
            var minuteTimestamp = new DateTime(
                quote.TimestampUtc.Year, quote.TimestampUtc.Month, quote.TimestampUtc.Day,
                quote.TimestampUtc.Hour, quote.TimestampUtc.Minute, 0, DateTimeKind.Utc);

            if (!existingTimestamps.Contains(minuteTimestamp))
            {
                await db.IntradayQuotes.AddAsync(new IntradayQuote
                {
                    CompanyId = company.Id,
                    Timestamp = minuteTimestamp,
                    Price = quote.CurrentPrice,
                    Volume = quote.DailyVolume
                }, ct);
            }
        }

        // Automatyczna konwersja starszych dni z IntradayQuotes na dzienne świece HistoricalCandles
        await ValuationCalculator.RolloverIntradayToHistoricalCandlesAsync(db, company.Id, ct);
        await ValuationCalculator.UpdateWeeklyMetricsAsync(db, company, ct);
    }

    private static LiveQuoteBroadcastDto MapToBroadcastDto(Company c) => new(
        Ticker: c.Ticker,
        Name: c.Name,
        Currency: c.Currency,
        IsIndex: c.IsIndex,
        CurrentPrice: c.CurrentPrice,
        DailyChangePct: c.DailyChangePct,
        WeeklyChangePct: c.WeeklyChangePct,
        DailyVolume: c.DailyVolume,
        DailyTurnover: c.DailyTurnover,
        PeRatio: c.PeRatio,
        LastUpdated: c.LastUpdated
    );
}