namespace StockAnalytics.Api.Services;

public record IndexCardDto(
    string Ticker,
    string Name,
    string Currency,
    decimal CurrentPrice,
    decimal DailyChangePct,
    decimal DailyHigh,
    decimal DailyLow,
    List<SparklinePointDto> Sparkline
);

public record SparklinePointDto(string Time, decimal Price);

public record SectorTurnoverDto(
    string Sector,
    string Currency,
    decimal TotalTurnover,
    decimal SharePct,
    int CompaniesCount,
    decimal AvgChangePct
);

public record MarketBreadthDto(
    int Advancing,
    int Declining,
    int Unchanged,
    int TotalCompanies
);

public record MarketOverviewResponseDto(
    DateTime ServerTimeUtc,
    List<IndexCardDto> Indices,
    MarketBreadthDto Breadth,
    List<SectorTurnoverDto> SectorTurnoverUsd,
    List<SectorTurnoverDto> SectorTurnoverPln,
    List<RankingItemDto> TopTurnoverLeaders
);

public record RankingItemDto(
    string Ticker,
    string Name,
    string Sector,
    string Currency,
    decimal CurrentPrice,
    decimal ChangePct,
    long Volume,
    decimal Turnover,
    decimal? PeRatio
);

public record MarketRankingsResponseDto(
    string Period,
    string Market,
    List<RankingItemDto> TopGainers,
    List<RankingItemDto> TopLosers,
    List<RankingItemDto> MostActive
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

public record ComparisonCompanyMetaDto(
    string Ticker,
    string Name,
    string Sector,
    string Currency,
    decimal CurrentPrice,
    decimal DailyChangePct,
    decimal PeriodReturnPct,
    decimal MarketCap,
    decimal? PeRatio,
    decimal? PbRatio,
    decimal? EvToEbitda,
    decimal? DividendYield
);

public record ComparisonResponseDto(
    string Range,
    string FinancialPeriod,
    List<ComparisonCompanyMetaDto> Companies,
    List<Dictionary<string, object>> NormalizedPriceSeries,
    List<Dictionary<string, object>> FinancialSeries
);

public record AuthRequestDto(string Email, string Password);

public record AuthResponseDto(string Token, string Email, DateTime ExpiresAtUtc);

public record WatchlistCreateUpdateDto(string Name);

public record WatchlistItemDto(
    string Ticker,
    string Name,
    string Sector,
    string Currency,
    decimal CurrentPrice,
    decimal DailyChangePct,
    decimal WeeklyChangePct,
    long DailyVolume,
    decimal DailyTurnover,
    decimal? PeRatio,
    DateTime AddedAt
);

public record WatchlistDto(
    int Id,
    string Name,
    DateTime CreatedAt,
    decimal AvgDailyChangePct,
    decimal AvgWeeklyChangePct,
    List<WatchlistItemDto> Items
);