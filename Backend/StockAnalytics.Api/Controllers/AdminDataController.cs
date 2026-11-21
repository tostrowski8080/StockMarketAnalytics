using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminDataController(
    AppDbContext db,
    HistoricalDataManager historicalManager,
    AlpacaMarketService alpacaService,
    IConfiguration configuration) : ControllerBase
{
    /// <summary>
    /// Zwraca pełną diagnostykę bazy danych, status zadań w tle oraz listę monitorowanych spółek.
    /// </summary>
    [HttpGet("status")]
    public async Task<IActionResult> GetSystemStatus(CancellationToken ct)
    {
        var companiesCount = await db.Companies.CountAsync(ct);
        var syncedCompaniesCount = await db.Companies.CountAsync(c => c.IsHistoricalDataSynced, ct);
        var candlesCount = await db.HistoricalCandles.CountAsync(ct);
        var intradayCount = await db.IntradayQuotes.CountAsync(ct);
        var reportsCount = await db.FinancialReports.CountAsync(ct);

        var snapshotPath = historicalManager.GetSnapshotFilePath();
        bool snapshotExists = System.IO.File.Exists(snapshotPath);

        var companies = await db.Companies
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
                c.PeRatio,
                c.PbRatio,
                c.EvToEbitda,
                c.DividendYield,
                c.IsHistoricalDataSynced,
                c.LastUpdated
            })
            .ToListAsync(ct);

        return Ok(new
        {
            StartupMode = configuration["MarketData:StartupHistoricalMode"] ?? "FromFile",
            AlpacaConfigured = alpacaService.IsConfigured,
            SnapshotFileExists = snapshotExists,
            IsSyncRunning = historicalManager.IsSyncRunning,
            SyncStatusMessage = historicalManager.CurrentStatusMessage,
            SyncProgress = new { historicalManager.ProcessedCount, historicalManager.TotalCount },
            LastHistoricalSyncUtc = historicalManager.LastHistoricalSyncUtc,
            DatabaseStats = new
            {
                CompaniesCount = companiesCount,
                SyncedCompaniesCount = syncedCompaniesCount,
                HistoricalCandlesCount = candlesCount,
                IntradayQuotesCount = intradayCount,
                FinancialReportsCount = reportsCount
            },
            Companies = companies
        });
    }

    /// <summary>
    /// Uruchamia w tle pobieranie danych historycznych z wybranego API ("auto", "yahoo", "stooq", "alpaca").
    /// </summary>
    [HttpPost("sync-history")]
    public IActionResult TriggerHistoricalSync([FromQuery] string provider = "auto")
    {
        if (historicalManager.IsSyncRunning)
            return Conflict(new { Message = "Synchronizacja historyczna już trwa w tle." });

        _ = Task.Run(() => historicalManager.SyncHistoricalDataFromApisAsync(provider, CancellationToken.None));

        return Accepted(new
        {
            Message = $"Rozpoczęto pobieranie danych historycznych w tle (Dostawca: {provider.ToUpper()}).",
            Provider = provider
        });
    }

    /// <summary>
    /// Zapisuje zawartość bazy danych do pliku Data/initial-historical-snapshot.json.
    /// </summary>
    [HttpPost("export-snapshot")]
    public async Task<IActionResult> ExportSnapshot(CancellationToken ct)
    {
        var result = await historicalManager.ExportToSnapshotFileAsync(ct);
        return Ok(new
        {
            result.Success,
            result.FilePath,
            result.CandlesCount,
            result.ReportsCount,
            Message = $"Zapisano plik Snapshot ({result.CandlesCount} świec, {result.ReportsCount} raportów)."
        });
    }

    /// <summary>
    /// Wczytuje dane historyczne z pliku Data/initial-historical-snapshot.json do bazy PostgreSQL.
    /// </summary>
    [HttpPost("import-snapshot")]
    public async Task<IActionResult> ImportSnapshot(CancellationToken ct)
    {
        if (historicalManager.IsSyncRunning)
            return Conflict(new { Message = "Poczekaj na zakończenie trwającej operacji." });

        var result = await historicalManager.ImportFromSnapshotFileAsync(ct);
        if (!result.Success)
            return NotFound(new { result.Message });

        return Ok(new { result.Message });
    }
}