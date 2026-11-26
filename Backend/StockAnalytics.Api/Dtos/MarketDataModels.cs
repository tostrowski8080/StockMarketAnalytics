namespace StockAnalytics.Api.Dtos;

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

public record LiveQuoteFetchResult(
    LiveQuoteData Quote,
    List<IntradayPointData> IntradayPoints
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
    string PeriodType,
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