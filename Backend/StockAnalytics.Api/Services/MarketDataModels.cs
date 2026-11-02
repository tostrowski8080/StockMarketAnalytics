namespace StockAnalytics.Api.Services;

public record LiveQuoteData(
    string Ticker,
    decimal CurrentPrice,
    decimal PreviousClose,
    decimal DailyOpen,
    decimal DailyHigh,
    decimal DailyLow,
    long DailyVolume,
    DateTime TimestampUtc
);

public record CandleData(
    DateOnly Date,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume
);

public record IntradayPointData(
    DateTime TimestampUtc,
    decimal Price,
    long Volume
);

public record FinancialReportData(
    string PeriodType, // "Q" lub "FY"
    int FiscalYear,
    int? FiscalQuarter,
    DateOnly ReportDate,
    decimal Revenue,
    decimal NetIncome,
    decimal Ebitda,
    decimal TotalDebt,
    decimal CashAndEquiv,
    decimal TotalEquity
);

public record CompanyFundamentalsBundle(
    long SharesOutstanding,
    decimal MarketCap,
    decimal? PeRatio,
    decimal? PbRatio,
    decimal? EvToEbitda,
    decimal? DividendYield,
    List<FinancialReportData> Reports
);

public record LiveQuoteBroadcastDto(
    string Ticker,
    string Name,
    string Currency,
    bool IsIndex,
    decimal CurrentPrice,
    decimal DailyChangePct,
    decimal WeeklyChangePct,
    long DailyVolume,
    decimal DailyTurnover,
    decimal? PeRatio,
    DateTime LastUpdated
);

// --- Struktura pliku initial-historical-snapshot.json ---
public class DatabaseSnapshotFile
{
    public DateTime ExportedAtUtc { get; set; }
    public List<CompanySnapshotItem> Companies { get; set; } = new();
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
    public List<CandleData> HistoricalCandles { get; set; } = new();
    public List<IntradayPointData> IntradayQuotes { get; set; } = new();
    public List<FinancialReportData> FinancialReports { get; set; } = new();
}