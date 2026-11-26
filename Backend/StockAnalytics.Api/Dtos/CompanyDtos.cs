namespace StockAnalytics.Api.Dtos;

public record CompanySummaryDto(
    string Ticker,
    string Name,
    string Sector,
    string Currency,
    bool IsIndex,
    decimal CurrentPrice,
    decimal DailyChangePct,
    decimal WeeklyChangePct,
    long DailyVolume,
    decimal DailyTurnover,
    decimal MarketCap,
    decimal? PeRatio,
    decimal? PbRatio,
    decimal? EvToEbitda,
    decimal? DividendYield
);

public record SectorBenchmarkDto(
    string Sector,
    int PeerCount,
    decimal? AvgPeRatio,
    decimal? AvgPbRatio,
    decimal? AvgEvToEbitda,
    decimal? AvgDividendYield
);

public record CompanyProfileResponseDto(
    string Ticker,
    string Name,
    string Sector,
    string Currency,
    bool IsIndex,
    decimal CurrentPrice,
    decimal PreviousClose,
    decimal DailyOpen,
    decimal DailyHigh,
    decimal DailyLow,
    decimal DailyChangePct,
    decimal WeeklyChangePct,
    long DailyVolume,
    long WeeklyVolume,
    decimal DailyTurnover,
    decimal MarketCap,
    long SharesOutstanding,
    decimal? PeRatio,
    decimal? PbRatio,
    decimal? EvToEbitda,
    decimal? DividendYield,
    decimal High52Week,
    decimal Low52Week,
    decimal Return1YPct,
    decimal VolatilityPct,
    decimal Beta,
    decimal MaxDrawdownPct,
    decimal? NetMarginPct,
    string BenchmarkTicker,
    DateTime LastUpdated,
    SectorBenchmarkDto SectorBenchmark
);

public record ChartPointDto(
    string TimeLabel,
    long UnixTimestamp,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume
);

public record FinancialReportItemDto(
    string PeriodLabel,
    string PeriodType,
    int FiscalYear,
    int? FiscalQuarter,
    DateOnly ReportDate,
    decimal Revenue,
    decimal? RevenueYoYPct,
    decimal NetIncome,
    decimal? NetIncomeYoYPct,
    decimal Ebitda,
    decimal TotalDebt,
    decimal CashAndEquiv,
    decimal TotalEquity,
    decimal? NetMarginPct,
    decimal? DebtToEquityRatio
);

public record ScreenerItemDto(
    string Ticker,
    string Name,
    string Sector,
    string Currency,
    decimal CurrentPrice,
    decimal DailyChangePct,
    decimal WeeklyChangePct,
    decimal Return1YPct,
    decimal MarketCap,
    decimal DailyTurnover,
    decimal? PeRatio,
    decimal? PbRatio,
    decimal? EvToEbitda,
    decimal? DividendYield,
    decimal? NetMarginPct,
    decimal? DebtToEquityRatio,
    decimal VolatilityPct,
    decimal Beta,
    decimal MaxDrawdownPct
);