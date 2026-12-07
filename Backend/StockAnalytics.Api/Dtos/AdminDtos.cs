namespace StockAnalytics.Api.Dtos;

public record SyncProgressDto(int ProcessedCount, int TotalCount);

public record DatabaseStatsDto(
    int CompaniesCount,
    int SyncedCompaniesCount,
    int HistoricalCandlesCount,
    int IntradayQuotesCount,
    int FinancialReportsCount
);

public record AdminSystemStatusDto(
    string StartupMode,
    bool AlpacaConfigured,
    bool SnapshotFileExists,
    bool IsSyncRunning,
    string SyncStatusMessage,
    SyncProgressDto SyncProgress,
    DateTime? LastHistoricalSyncUtc,
    string LiveUsProvider,
    string LivePlProvider,
    bool IsLiveFeedEnabled,
    DatabaseStatsDto DatabaseStats
);

public record LiveSettingsUpdateDto(string UsProvider, string PlProvider);

public record SyncTriggerResponseDto(string Message, string Provider);

public record SnapshotExportResponseDto(
    bool Success,
    string FilePath,
    int CandlesCount,
    int ReportsCount,
    string Message
);

public record ActionMessageDto(string Message);

public class DatabaseSnapshotFile
{
    public DateTime ExportedAtUtc { get; set; }
    public List<CompanySnapshotItem> Companies { get; set; } = [];
}

public class CompanySnapshotItem
{
    public string Ticker { get; set; } = string.Empty;
    public long SharesOutstanding { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal PreviousClose { get; set; }
    public decimal DailyOpen { get; set; }
    public decimal DailyHigh { get; set; }
    public decimal DailyLow { get; set; }
    public decimal DailyChangePct { get; set; }
    public decimal WeeklyChangePct { get; set; }
    public long DailyVolume { get; set; }
    public long WeeklyVolume { get; set; }
    public decimal DailyTurnover { get; set; }
    public decimal MarketCap { get; set; }
    public decimal? PeRatio { get; set; }
    public decimal? PbRatio { get; set; }
    public decimal? EvToEbitda { get; set; }
    public decimal? DividendYield { get; set; }
    public List<CandleData> HistoricalCandles { get; set; } = [];
    public List<IntradayPointData> IntradayQuotes { get; set; } = [];
    public List<FinancialReportData> FinancialReports { get; set; } = [];
}