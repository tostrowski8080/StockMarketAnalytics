using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services;

public class HistoricalDataManager(
    IServiceScopeFactory scopeFactory,
    YahooFinanceService yahooService,
    AlpacaMarketService alpacaService,
    StooqMarketService stooqService,
    IConfiguration configuration,
    ILogger<HistoricalDataManager> logger)
{
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    public bool IsSyncRunning { get; private set; }
    public string CurrentStatusMessage { get; private set; } = "Gotowy";
    public int ProcessedCount { get; private set; }
    public int TotalCount { get; private set; }
    public DateTime? LastHistoricalSyncUtc { get; private set; }

    public string GetSnapshotFilePath()
    {
        var fileName = configuration["MarketData:SnapshotFileName"] ?? "initial-historical-snapshot.json";
        return Path.Combine(AppContext.BaseDirectory, "Data", fileName);
    }

    /// <summary>
    /// Wykonywane przy starcie kontenera zgodnie z opcją StartupHistoricalMode ("FromFile", "FromApiIfEmpty", "None").
    /// </summary>
    public async Task InitializeOnStartupAsync(CancellationToken ct = default)
    {
        var mode = configuration["MarketData:StartupHistoricalMode"] ?? "FromFile";
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        bool hasAnyCandles = await db.HistoricalCandles.AnyAsync(ct);
        if (hasAnyCandles)
        {
            logger.LogInformation("Baza danych zawiera już dane historyczne. Tryb startowy ({Mode}) pominięty.", mode);
            CurrentStatusMessage = "Dane historyczne obecne w bazie PostgreSQL.";
            return;
        }

        if (string.Equals(mode, "FromFile", StringComparison.OrdinalIgnoreCase))
        {
            var path = GetSnapshotFilePath();
            if (File.Exists(path))
            {
                logger.LogInformation("Wczytywanie danych historycznych z pliku Snapshot: {Path}", path);
                await ImportFromSnapshotFileAsync(ct);
            }
            else
            {
                logger.LogInformation("Brak pliku Snapshot ({Path}). Strona działa w trybie bieżącym – możesz pobrać historię w panelu Admina.", path);
                CurrentStatusMessage = "Brak pliku Snapshot – oczekuje na komendę Admina.";
            }
        }
        else if (string.Equals(mode, "FromApiIfEmpty", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogInformation("Tryb FromApiIfEmpty: Uruchamianie pobrania historii w tle...");
            _ = Task.Run(() => SyncHistoricalDataFromApisAsync("auto", CancellationToken.None), ct);
        }
        else
        {
            logger.LogInformation("Tryb startowy 'None': Aplikacja uruchomiona wyłącznie ze słownikiem spółek (zbieranie bieżące).");
            CurrentStatusMessage = "Tryb tylko bieżący (None) – historia na żądanie Admina.";
        }
    }

    /// <summary>
    /// Pobiera dane historyczne z API na żądanie administratora.
    /// Parametr candleProvider: "auto" (Yahoo + fallback Stooq/Alpaca), "yahoo", "stooq", "alpaca".
    /// </summary>
    public async Task SyncHistoricalDataFromApisAsync(string candleProvider = "auto", CancellationToken ct = default)
    {
        if (!await _syncLock.WaitAsync(0, ct))
        {
            logger.LogWarning("Synchronizacja historyczna już trwa.");
            return;
        }

        IsSyncRunning = true;
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            int years = configuration.GetValue<int>("MarketData:InitialBackfillYears", 5);
            var companies = await db.Companies.OrderBy(c => c.Id).ToListAsync(ct);

            TotalCount = companies.Count;
            ProcessedCount = 0;

            foreach (var company in companies)
            {
                ct.ThrowIfCancellationRequested();
                ProcessedCount++;
                CurrentStatusMessage = $"[{ProcessedCount}/{TotalCount}] Pobieranie historii dla {company.Ticker} ({candleProvider.ToUpper()})...";
                logger.LogInformation("{Status}", CurrentStatusMessage);

                // 1. Pobieranie świec dziennych OHLCV wg wybranego dostawcy (Dual-System)
                List<CandleData> candles = [];

                if (string.Equals(candleProvider, "stooq", StringComparison.OrdinalIgnoreCase))
                {
                    candles = await stooqService.GetHistoricalCandlesAsync(company.Ticker, years, ct);
                }
                else if (string.Equals(candleProvider, "alpaca", StringComparison.OrdinalIgnoreCase))
                {
                    candles = await alpacaService.GetHistoricalCandlesAsync(company.Ticker, years, ct);
                    if (candles.Count == 0)
                        candles = await yahooService.GetHistoricalCandlesAsync(company.Ticker, years, ct);
                }
                else // "auto" lub "yahoo"
                {
                    candles = await yahooService.GetHistoricalCandlesAsync(company.Ticker, years, ct);
                    if (candles.Count == 0)
                    {
                        logger.LogInformation("Fallback świec historycznych dla {Ticker} -> próba przez Stooq/Alpaca", company.Ticker);
                        candles = company.Currency == "USD" && alpacaService.IsConfigured
                            ? await alpacaService.GetHistoricalCandlesAsync(company.Ticker, years, ct)
                            : await stooqService.GetHistoricalCandlesAsync(company.Ticker, years, ct);
                    }
                }

                if (candles.Count > 0)
                {
                    await UpsertHistoricalCandlesAsync(db, company.Id, candles, ct);
                }

                // 2. Pobranie gęstych notowań 5-minutowych z ostatnich 5 sesji (Intraday Backfill)
                var intradayPoints = await yahooService.GetRecentIntradayBackfillAsync(company.Ticker, ct);
                if (intradayPoints.Count > 0)
                {
                    await UpsertIntradayPointsAsync(db, company.Id, intradayPoints, ct);
                }

                // 3. Pobranie sprawozdań finansowych (Q i FY) oraz wskaźników wyceny (tylko dla spółek)
                if (!company.IsIndex)
                {
                    var bundle = await yahooService.GetFundamentalsAndReportsAsync(company.Ticker, ct);
                    if (bundle is not null)
                    {
                        if (bundle.SharesOutstanding > 0) company.SharesOutstanding = bundle.SharesOutstanding;
                        if (bundle.MarketCap > 0) company.MarketCap = bundle.MarketCap;
                        if (bundle.PeRatio.HasValue) company.PeRatio = bundle.PeRatio;
                        if (bundle.PbRatio.HasValue) company.PbRatio = bundle.PbRatio;
                        if (bundle.EvToEbitda.HasValue) company.EvToEbitda = bundle.EvToEbitda;
                        if (bundle.DividendYield.HasValue) company.DividendYield = bundle.DividendYield;

                        if (bundle.Reports.Count > 0)
                        {
                            await UpsertFinancialReportsAsync(db, company.Id, bundle.Reports, ct);
                        }
                    }
                }

                // 4. Uzupełnienie aktualnego kursu ze świec, jeśli spółka nie miała jeszcze odczytu Live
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

                company.IsHistoricalDataSynced = candles.Count > 0;
                company.LastUpdated = DateTime.UtcNow;

                await db.SaveChangesAsync(ct);
                await Task.Delay(350, ct); // Bezpieczny odstęp dla darmowych API
            }

            LastHistoricalSyncUtc = DateTime.UtcNow;
            CurrentStatusMessage = $"Zakończono pomyślnie synchronizację dla {TotalCount} podmiotów.";
            logger.LogInformation("{Status}", CurrentStatusMessage);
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

    /// <summary>
    /// Eksportuje całą zawartość analityczną bazy danych do pojedynczego pliku JSON (dołączanego do kodu projektu).
    /// </summary>
    public async Task<(bool Success, string FilePath, int CandlesCount, int ReportsCount)> ExportToSnapshotFileAsync(
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var companies = await db.Companies
            .Include(c => c.HistoricalCandles)
            .Include(c => c.IntradayQuotes)
            .Include(c => c.FinancialReports)
            .OrderBy(c => c.Id)
            .AsNoTracking()
            .ToListAsync(ct);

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
                HistoricalCandles = c.HistoricalCandles
                    .OrderBy(h => h.Date)
                    .Select(h => new CandleData(h.Date, h.Open, h.High, h.Low, h.Close, h.Volume))
                    .ToList(),
                IntradayQuotes = c.IntradayQuotes
                    .OrderBy(q => q.Timestamp)
                    .Select(q => new IntradayPointData(q.Timestamp, q.Price, q.Volume))
                    .ToList(),
                FinancialReports = c.FinancialReports
                    .OrderByDescending(r => r.ReportDate)
                    .Select(r => new FinancialReportData(
                        r.PeriodType, r.FiscalYear, r.FiscalQuarter, r.ReportDate,
                        r.Revenue, r.NetIncome, r.Ebitda, r.TotalDebt, r.CashAndEquiv, r.TotalEquity))
                    .ToList()
            }).ToList()
        };

        var filePath = GetSnapshotFilePath();
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

        var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = false });
        await File.WriteAllTextAsync(filePath, json, ct);

        int totalCandles = snapshot.Companies.Sum(c => c.HistoricalCandles.Count);
        int totalReports = snapshot.Companies.Sum(c => c.FinancialReports.Count);

        CurrentStatusMessage = $"Wyeksportowano Snapshot do pliku ({totalCandles} świec, {totalReports} raportów).";
        logger.LogInformation("{Status} Ścieżka: {Path}", CurrentStatusMessage, filePath);

        return (true, filePath, totalCandles, totalReports);
    }

    /// <summary>
    /// Wczytuje dane historyczne i finansowe z lokalnego pliku JSON bezpośrednio do bazy PostgreSQL.
    /// </summary>
    public async Task<(bool Success, string Message)> ImportFromSnapshotFileAsync(CancellationToken ct = default)
    {
        var filePath = GetSnapshotFilePath();
        if (!File.Exists(filePath))
            return (false, $"Plik Snapshot nie istnieje w ścieżce: {filePath}");

        await _syncLock.WaitAsync(ct);
        IsSyncRunning = true;
        try
        {
            CurrentStatusMessage = "Wczytywanie danych historycznych z lokalnego pliku Snapshot...";
            var json = await File.ReadAllTextAsync(filePath, ct);
            var snapshot = JsonSerializer.Deserialize<DatabaseSnapshotFile>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (snapshot is null || snapshot.Companies.Count == 0)
                return (false, "Plik Snapshot jest pusty lub uszkodzony.");

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var dbCompanies = await db.Companies.ToDictionaryAsync(c => c.Ticker, StringComparer.OrdinalIgnoreCase, ct);

            int importedCandles = 0;
            int importedReports = 0;

            foreach (var item in snapshot.Companies)
            {
                if (!dbCompanies.TryGetValue(item.Ticker, out var company))
                    continue;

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
            LastHistoricalSyncUtc = DateTime.UtcNow;
            CurrentStatusMessage = $"Zaimportowano z pliku Snapshot: {importedCandles} nowych świec i {importedReports} raportów.";
            logger.LogInformation("{Status}", CurrentStatusMessage);

            return (true, CurrentStatusMessage);
        }
        finally
        {
            IsSyncRunning = false;
            _syncLock.Release();
        }
    }

    private static async Task<int> UpsertHistoricalCandlesAsync(
        AppDbContext db, int companyId, List<CandleData> candles, CancellationToken ct)
    {
        var existingDates = await db.HistoricalCandles
            .Where(h => h.CompanyId == companyId)
            .Select(h => h.Date)
            .ToHashSetAsync(ct);

        var newEntities = candles
            .Where(c => !existingDates.Contains(c.Date))
            .Select(c => new HistoricalCandle
            {
                CompanyId = companyId,
                Date = c.Date,
                Open = c.Open,
                High = c.High,
                Low = c.Low,
                Close = c.Close,
                Volume = c.Volume
            })
            .ToList();

        if (newEntities.Count > 0)
            await db.HistoricalCandles.AddRangeAsync(newEntities, ct);

        return newEntities.Count;
    }

    private static async Task UpsertIntradayPointsAsync(
        AppDbContext db, int companyId, List<IntradayPointData> points, CancellationToken ct)
    {
        var existingTimestamps = await db.IntradayQuotes
            .Where(q => q.CompanyId == companyId)
            .Select(q => q.Timestamp)
            .ToHashSetAsync(ct);

        var newEntities = points
            .Where(p => !existingTimestamps.Contains(p.TimestampUtc))
            .Select(p => new IntradayQuote
            {
                CompanyId = companyId,
                Timestamp = p.TimestampUtc,
                Price = p.Price,
                Volume = p.Volume
            })
            .ToList();

        if (newEntities.Count > 0)
            await db.IntradayQuotes.AddRangeAsync(newEntities, ct);
    }

    private static async Task<int> UpsertFinancialReportsAsync(
        AppDbContext db, int companyId, List<FinancialReportData> reports, CancellationToken ct)
    {
        var existingKeys = await db.FinancialReports
            .Where(r => r.CompanyId == companyId)
            .Select(r => new { r.PeriodType, r.FiscalYear, r.FiscalQuarter })
            .ToListAsync(ct);

        var keySet = existingKeys
            .Select(k => $"{k.PeriodType}_{k.FiscalYear}_{k.FiscalQuarter ?? 0}")
            .ToHashSet();

        var newEntities = new List<FinancialReport>();
        foreach (var r in reports)
        {
            var key = $"{r.PeriodType}_{r.FiscalYear}_{r.FiscalQuarter ?? 0}";
            if (!keySet.Add(key))
                continue;

            newEntities.Add(new FinancialReport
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
            });
        }

        if (newEntities.Count > 0)
            await db.FinancialReports.AddRangeAsync(newEntities, ct);

        return newEntities.Count;
    }
}