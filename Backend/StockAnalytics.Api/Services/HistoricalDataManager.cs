using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;
using StockAnalytics.Api.Services.Providers;

namespace StockAnalytics.Api.Services;

public class HistoricalDataManager(
    IServiceScopeFactory scopeFactory,
    IEnumerable<IHistoricalCandleProvider> candleProviders,
    IFundamentalsProvider fundamentalsProvider,
    IOptions<MarketDataOptions> options,
    ILogger<HistoricalDataManager> logger,
    SecEdgarService secEdgarService)
{
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    public bool IsSyncRunning { get; private set; }
    public string CurrentStatusMessage { get; private set; } = "Gotowy";
    public int ProcessedCount { get; private set; }
    public int TotalCount { get; private set; }
    public DateTime? LastHistoricalSyncUtc { get; private set; }
    public string LiveUsProvider { get; private set; } = "auto";
    public string LivePlProvider { get; private set; } = "auto";
    public bool IsLiveFeedEnabled =>
        !string.Equals(LiveUsProvider, "none", StringComparison.OrdinalIgnoreCase) ||
        !string.Equals(LivePlProvider, "none", StringComparison.OrdinalIgnoreCase);

    public string GetSnapshotFilePath() =>
        Path.Combine(AppContext.BaseDirectory, "Data", options.Value.SnapshotFileName);

    public async Task<AdminSystemStatusDto> GetSystemStatusAsync(CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var stats = new DatabaseStatsDto(
            CompaniesCount: await db.Companies.CountAsync(ct),
            SyncedCompaniesCount: await db.Companies.CountAsync(c => c.IsHistoricalDataSynced, ct),
            HistoricalCandlesCount: await db.HistoricalCandles.CountAsync(ct),
            IntradayQuotesCount: await db.IntradayQuotes.CountAsync(ct),
            FinancialReportsCount: await db.FinancialReports.CountAsync(ct)
        );

        return new AdminSystemStatusDto(
            StartupMode: options.Value.StartupHistoricalMode,
            AlpacaConfigured: options.Value.IsAlpacaConfigured,
            SnapshotFileExists: File.Exists(GetSnapshotFilePath()),
            IsSyncRunning: IsSyncRunning,
            SyncStatusMessage: CurrentStatusMessage,
            SyncProgress: new SyncProgressDto(ProcessedCount, TotalCount),
            LastHistoricalSyncUtc: LastHistoricalSyncUtc,
            LiveUsProvider: LiveUsProvider,
            LivePlProvider: LivePlProvider,
            IsLiveFeedEnabled: IsLiveFeedEnabled,
            DatabaseStats: stats
        );
    }

    public async Task InitializeOnStartupAsync(CancellationToken ct = default)
    {
        var mode = options.Value.StartupHistoricalMode;
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (await db.HistoricalCandles.AnyAsync(ct))
        {
            CurrentStatusMessage = "Dane historyczne obecne w bazie danych.";
            return;
        }

        if (string.Equals(mode, "FromFile", StringComparison.OrdinalIgnoreCase))
        {
            var path = GetSnapshotFilePath();
            if (File.Exists(path))
            {
                await using var stream = File.OpenRead(path);
                await ImportFromSnapshotStreamAsync(stream, ct);
            }
            else
            {
                CurrentStatusMessage = "Brak pliku Snapshot.";
            }
        }
        else if (string.Equals(mode, "FromApiIfEmpty", StringComparison.OrdinalIgnoreCase))
        {
            _ = Task.Run(() => SyncHistoricalDataFromApisAsync("auto", "auto", true, CancellationToken.None), ct);
        }
        else
        {
            CurrentStatusMessage = "Tryb tylko bieżący (None).";
        }
    }

    public async Task SyncHistoricalDataFromApisAsync(
        string usProvider = "auto",
        string plProvider = "auto",
        bool includeFundamentals = true,
        CancellationToken ct = default)
    {
        if (!await _syncLock.WaitAsync(0, ct))
            return;

        IsSyncRunning = true;
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            int years = options.Value.InitialBackfillYears;
            var companies = await db.Companies.OrderBy(c => c.Id).ToListAsync(ct);

            TotalCount = companies.Count;
            ProcessedCount = 0;

            foreach (var company in companies)
            {
                ct.ThrowIfCancellationRequested();
                ProcessedCount++;

                string selectedProvider = company.Currency == "PLN" ? plProvider : usProvider;
                if (string.Equals(selectedProvider, "none", StringComparison.OrdinalIgnoreCase))
                    continue;

                CurrentStatusMessage = $"[{ProcessedCount}/{TotalCount}] {company.Ticker} ({company.Currency}) -> {selectedProvider.ToUpper()}...";

                var candles = await FetchCandlesWithFallbackAsync(company, selectedProvider, years, ct);
                if (candles.Count > 0)
                {
                    await UpsertHistoricalCandlesAsync(db, company.Id, candles, ct);
                    await db.SaveChangesAsync(ct);
                }

                var intradayPoints = await fundamentalsProvider.GetRecentIntradayBackfillAsync(company.Ticker, ct);
                if (intradayPoints.Count > 0)
                {
                    await UpsertIntradayPointsAsync(db, company.Id, intradayPoints, ct);
                    await db.SaveChangesAsync(ct);
                }

                if (includeFundamentals && !company.IsIndex)
                {
                    var bundle = await fundamentalsProvider.GetFundamentalsAndReportsAsync(company.Ticker, ct);
                    if (bundle is not null)
                    {
                        if (bundle.SharesOutstanding > 0) company.SharesOutstanding = bundle.SharesOutstanding;
                        if (bundle.MarketCap > 0) company.MarketCap = bundle.MarketCap;
                        if (bundle.PeRatio.HasValue) company.PeRatio = bundle.PeRatio;
                        if (bundle.PbRatio.HasValue) company.PbRatio = bundle.PbRatio;
                        if (bundle.EvToEbitda.HasValue) company.EvToEbitda = bundle.EvToEbitda;
                        if (bundle.DividendYield.HasValue) company.DividendYield = bundle.DividendYield;

                        if (bundle.Reports.Count > 0)
                            await UpsertFinancialReportsAsync(db, company.Id, bundle.Reports, ct);
                    }
                    if (company.Currency == "USD")
                    {
                        var secReports = await secEdgarService.GetExtendedUsReportsAsync(company.Ticker, ct);
                        if (secReports.Count > 0)
                            await UpsertFinancialReportsAsync(db, company.Id, secReports, ct);
                    }
                }

                if (company.CurrentPrice <= 0 && candles.Count > 0)
                {
                    var last = candles.Last();
                    var prev = candles.Count >= 2 ? candles[^2] : last;
                    company.CurrentPrice = last.Close;
                    company.PreviousClose = prev.Close;
                    company.DailyOpen = last.Open;
                    company.DailyHigh = last.High;
                    company.DailyLow = last.Low;
                    company.DailyVolume = last.Volume;
                    company.DailyTurnover = Math.Round(last.Close * last.Volume, 2);
                    if (prev.Close > 0)
                        company.DailyChangePct = Math.Round(((last.Close - prev.Close) / prev.Close) * 100m, 4);
                }

                var savedReports = await db.FinancialReports.Where(r => r.CompanyId == company.Id).ToListAsync(ct);
                ValuationCalculator.RecalculateRatiosFromReports(company, savedReports);
                await ValuationCalculator.UpdateWeeklyMetricsAsync(db, company, ct);

                company.IsHistoricalDataSynced = company.IsHistoricalDataSynced || candles.Count > 0;
                company.LastUpdated = DateTime.UtcNow;

                await db.SaveChangesAsync(ct);
                await Task.Delay(900, ct);
            }

            LastHistoricalSyncUtc = DateTime.UtcNow;
            CurrentStatusMessage = $"Zakończono synchronizację (USA: {usProvider.ToUpper()}, GPW: {plProvider.ToUpper()}).";
        }
        catch (Exception ex)
        {
            CurrentStatusMessage = $"Błąd synchronizacji: {ex.Message}";
            logger.LogError(ex, "Błąd podczas synchronizacji danych historycznych");
        }
        finally
        {
            IsSyncRunning = false;
            _syncLock.Release();
        }
    }

    public async Task<string> ClearHistoricalDataAsync(CancellationToken ct = default)
    {
        if (IsSyncRunning)
            throw new InvalidOperationException("Nie można wyczyścić bazy podczas trwającej synchronizacji.");

        await _syncLock.WaitAsync(ct);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            int deletedCandles = await db.HistoricalCandles.ExecuteDeleteAsync(ct);
            int deletedIntraday = await db.IntradayQuotes.ExecuteDeleteAsync(ct);
            int deletedReports = await db.FinancialReports.ExecuteDeleteAsync(ct);

            await db.Companies.ExecuteUpdateAsync(s => s
                .SetProperty(c => c.IsHistoricalDataSynced, false)
                .SetProperty(c => c.WeeklyChangePct, 0m)
                .SetProperty(c => c.WeeklyVolume, 0L), ct);

            LastHistoricalSyncUtc = null;
            CurrentStatusMessage = $"Wyczyszczono bazę: usunięto {deletedCandles} świec, {deletedIntraday} pkt intraday oraz {deletedReports} raportów.";
            logger.LogInformation("{Status}", CurrentStatusMessage);
            return CurrentStatusMessage;
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<(byte[] Bytes, string FileName)> ExportSnapshotBytesAsync(CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var companies = await db.Companies
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .ToListAsync(ct);

        var candlesByCompany = (await db.HistoricalCandles
            .AsNoTracking()
            .OrderBy(h => h.Date)
            .ToListAsync(ct))
            .ToLookup(h => h.CompanyId);

        var intradayByCompany = (await db.IntradayQuotes
            .AsNoTracking()
            .OrderBy(q => q.Timestamp)
            .ToListAsync(ct))
            .ToLookup(q => q.CompanyId);

        var reportsByCompany = (await db.FinancialReports
            .AsNoTracking()
            .OrderByDescending(r => r.ReportDate)
            .ToListAsync(ct))
            .ToLookup(r => r.CompanyId);

        var snapshot = new DatabaseSnapshotFile
        {
            ExportedAtUtc = DateTime.UtcNow,
            Companies = companies.Select(c => new CompanySnapshotItem
            {
                Ticker = c.Ticker,
                SharesOutstanding = c.SharesOutstanding,
                CurrentPrice = c.CurrentPrice,
                PreviousClose = c.PreviousClose,
                DailyOpen = c.DailyOpen,
                DailyHigh = c.DailyHigh,
                DailyLow = c.DailyLow,
                DailyChangePct = c.DailyChangePct,
                WeeklyChangePct = c.WeeklyChangePct,
                DailyVolume = c.DailyVolume,
                WeeklyVolume = c.WeeklyVolume,
                DailyTurnover = c.DailyTurnover,
                MarketCap = c.MarketCap,
                PeRatio = c.PeRatio,
                PbRatio = c.PbRatio,
                EvToEbitda = c.EvToEbitda,
                DividendYield = c.DividendYield,
                HistoricalCandles = candlesByCompany[c.Id]
                    .Select(h => new CandleData(h.Date, h.Open, h.High, h.Low, h.Close, h.Volume))
                    .ToList(),
                IntradayQuotes = intradayByCompany[c.Id]
                    .Select(q => new IntradayPointData(q.Timestamp, q.Price, q.Volume))
                    .ToList(),
                FinancialReports = reportsByCompany[c.Id]
                    .Select(r => new FinancialReportData(
                        r.PeriodType, r.FiscalYear, r.FiscalQuarter, r.ReportDate,
                        r.Revenue, r.NetIncome, r.Ebitda, r.TotalDebt, r.CashAndEquiv, r.TotalEquity))
                    .ToList()
            }).ToList()
        };

        var bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot);
        var fileName = $"stock-analytics-snapshot-{DateTime.UtcNow:yyyyMMdd-HHmm}.json";
        CurrentStatusMessage = "Wygenerowano plik Snapshot.";

        return (bytes, fileName);
    }

    public async Task<string> ImportFromSnapshotStreamAsync(Stream jsonStream, CancellationToken ct = default)
    {
        if (IsSyncRunning)
            throw new InvalidOperationException("Poczekaj na zakończenie trwającej operacji.");

        await _syncLock.WaitAsync(ct);
        TotalCount = 0;
        ProcessedCount = 0;
        IsSyncRunning = true;
        try
        {
            CurrentStatusMessage = "Przetwarzanie pliku Snapshot";
            var snapshot = await JsonSerializer.DeserializeAsync<DatabaseSnapshotFile>(
                jsonStream,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                ct);

            if (snapshot is null || snapshot.Companies.Count == 0)
                throw new ArgumentException("Przesłany plik Snapshot jest pusty lub ma nieprawidłowy format.");

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbCompanies = await db.Companies.ToDictionaryAsync(c => c.Ticker, StringComparer.OrdinalIgnoreCase, ct);

            int importedCandles = 0, importedReports = 0;

            foreach (var item in snapshot.Companies)
            {
                if (!dbCompanies.TryGetValue(item.Ticker, out var company)) continue;

                company.SharesOutstanding = item.SharesOutstanding;
                company.CurrentPrice = item.CurrentPrice;
                company.PreviousClose = item.PreviousClose;
                company.DailyOpen = item.DailyOpen;
                company.DailyHigh = item.DailyHigh;
                company.DailyLow = item.DailyLow;
                company.DailyChangePct = item.DailyChangePct;
                company.WeeklyChangePct = item.WeeklyChangePct;
                company.DailyVolume = item.DailyVolume;
                company.WeeklyVolume = item.WeeklyVolume;
                company.DailyTurnover = item.DailyTurnover;
                company.MarketCap = item.MarketCap;
                company.PeRatio = item.PeRatio;
                company.PbRatio = item.PbRatio;
                company.EvToEbitda = item.EvToEbitda;
                company.DividendYield = item.DividendYield;
                company.IsHistoricalDataSynced = item.HistoricalCandles.Count > 0;
                company.LastUpdated = DateTime.UtcNow;

                importedCandles += await UpsertHistoricalCandlesAsync(db, company.Id, item.HistoricalCandles, ct);
                await UpsertIntradayPointsAsync(db, company.Id, item.IntradayQuotes, ct);
                importedReports += await UpsertFinancialReportsAsync(db, company.Id, item.FinancialReports, ct);
            }

            await db.SaveChangesAsync(ct);

            foreach (var company in dbCompanies.Values)
            {
                await ValuationCalculator.UpdateWeeklyMetricsAsync(db, company, ct);
            }
            await db.SaveChangesAsync(ct);
            LastHistoricalSyncUtc = DateTime.UtcNow;
            CurrentStatusMessage = $"Zaimportowano z pliku Snapshot: {importedCandles} nowych świec i {importedReports} raportów.";
            return CurrentStatusMessage;
        }
        finally
        {
            IsSyncRunning = false;
            _syncLock.Release();
        }
    }

    private async Task<List<CandleData>> FetchCandlesWithFallbackAsync(
            Company company, string requestedProvider, int years, CancellationToken ct)
    {
        if (string.Equals(requestedProvider, "auto", StringComparison.OrdinalIgnoreCase))
        {
            var autoChain = candleProviders
                .Where(p => p.IsAvailable && p.CanHandle(company))
                .OrderBy(p => p.ProviderName switch
                {
                    "yahoo" => 0,
                    "alpaca" => 1,
                    _ => 2
                })
                .ToList();

            foreach (var provider in autoChain)
            {
                var candles = await provider.GetHistoricalCandlesAsync(company.Ticker, years, ct);
                if (candles.Count > 0) return candles;
            }

            logger.LogWarning("Tryb AUTO: żaden z dostępnych dostawców nie zwrócił świec dla {Ticker}.", company.Ticker);
            return [];
        }

        var chosen = candleProviders.FirstOrDefault(p =>
            string.Equals(p.ProviderName, requestedProvider, StringComparison.OrdinalIgnoreCase));

        if (chosen is null)
        {
            logger.LogWarning(
                "Nieznany dostawca '{Provider}' dla {Ticker} — pominięto bez fallbacku.",
                requestedProvider, company.Ticker);
            return [];
        }

        if (!chosen.IsAvailable || !chosen.CanHandle(company))
        {
            logger.LogWarning(
                "Dostawca '{Provider}' jest niedostępny lub nie obsługuje {Ticker} ({Currency}, IsIndex={IsIndex}) — pominięto bez fallbacku.",
                chosen.ProviderName, company.Ticker, company.Currency, company.IsIndex);
            return [];
        }

        return await chosen.GetHistoricalCandlesAsync(company.Ticker, years, ct);
    }

    private static async Task<int> UpsertHistoricalCandlesAsync(AppDbContext db, int companyId, List<CandleData> candles, CancellationToken ct)
    {
        var existingDates = await db.HistoricalCandles.Where(h => h.CompanyId == companyId).Select(h => h.Date).ToHashSetAsync(ct);
        var newEntities = candles.Where(c => !existingDates.Contains(c.Date)).Select(c => new HistoricalCandle
        {
            CompanyId = companyId,
            Date = c.Date,
            Open = c.Open,
            High = c.High,
            Low = c.Low,
            Close = c.Close,
            Volume = c.Volume
        }).ToList();

        if (newEntities.Count > 0) await db.HistoricalCandles.AddRangeAsync(newEntities, ct);
        return newEntities.Count;
    }

    private static async Task UpsertIntradayPointsAsync(AppDbContext db, int companyId, List<IntradayPointData> points, CancellationToken ct)
    {
        var existing = await db.IntradayQuotes.Where(q => q.CompanyId == companyId).Select(q => q.Timestamp).ToHashSetAsync(ct);
        var newEntities = points.Where(p => !existing.Contains(p.TimestampUtc)).Select(p => new IntradayQuote
        {
            CompanyId = companyId,
            Timestamp = p.TimestampUtc,
            Price = p.Price,
            Volume = p.Volume
        }).ToList();

        if (newEntities.Count > 0) await db.IntradayQuotes.AddRangeAsync(newEntities, ct);
    }

    private static async Task<int> UpsertFinancialReportsAsync(AppDbContext db, int companyId, List<FinancialReportData> reports, CancellationToken ct)
    {
        var dbReports = await db.FinancialReports
            .Where(r => r.CompanyId == companyId)
            .ToListAsync(ct);

        var localReports = db.FinancialReports.Local
            .Where(r => r.CompanyId == companyId)
            .ToList();

        var existingByKey = new Dictionary<string, FinancialReport>();
        foreach (var existing in dbReports.Concat(localReports))
        {
            var key = $"{existing.PeriodType}_{existing.FiscalYear}_{existing.FiscalQuarter ?? 0}";
            existingByKey.TryAdd(key, existing);
        }

        int addedCount = 0;
        foreach (var r in reports)
        {
            var key = $"{r.PeriodType}_{r.FiscalYear}_{r.FiscalQuarter ?? 0}";
            if (existingByKey.TryGetValue(key, out var existing))
            {
                existing.ReportDate = r.ReportDate;
                if (r.Revenue != 0m) existing.Revenue = r.Revenue;
                if (r.NetIncome != 0m) existing.NetIncome = r.NetIncome;
                if (r.Ebitda != 0m) existing.Ebitda = r.Ebitda;
                if (r.TotalDebt != 0m) existing.TotalDebt = r.TotalDebt;
                if (r.CashAndEquiv != 0m) existing.CashAndEquiv = r.CashAndEquiv;
                if (r.TotalEquity != 0m) existing.TotalEquity = r.TotalEquity;
                continue;
            }

            var entity = new FinancialReport
            {
                CompanyId = companyId,
                PeriodType = r.PeriodType,
                FiscalYear = r.FiscalYear,
                FiscalQuarter = r.FiscalQuarter,
                ReportDate = r.ReportDate,
                Revenue = r.Revenue,
                NetIncome = r.NetIncome,
                Ebitda = r.Ebitda,
                TotalDebt = r.TotalDebt,
                CashAndEquiv = r.CashAndEquiv,
                TotalEquity = r.TotalEquity
            };
            existingByKey[key] = entity;
            await db.FinancialReports.AddAsync(entity, ct);
            addedCount++;
        }

        return addedCount;
    }

    public string UpdateLiveProviders(string usProvider, string plProvider)
    {
        LiveUsProvider = NormalizeLiveProvider(usProvider, ["auto", "yahoo", "alpaca", "none"]);
        LivePlProvider = NormalizeLiveProvider(plProvider, ["auto", "yahoo", "stooq", "none"]);

        return IsLiveFeedEnabled
            ? $"Zaktualizowano źródła danych bieżących (USA: {LiveUsProvider.ToUpper()}, GPW: {LivePlProvider.ToUpper()})."
            : "Wyłączono pobieranie danych bieżących dla obu rynków (tryb OFFLINE).";
    }

    private static string NormalizeLiveProvider(string value, string[] allowed)
    {
        var normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (!allowed.Contains(normalized))
            throw new ArgumentException($"Nieobsługiwany dostawca danych bieżących: '{value}'.");
        return normalized;
    }
}