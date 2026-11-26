namespace StockAnalytics.Api.Dtos;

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
    decimal? DividendYield,
    decimal? NetMarginPct,
    decimal VolatilityPct,
    decimal Beta,
    decimal MaxDrawdownPct
);

public record ComparisonResponseDto(
    string Range,
    string FinancialPeriod,
    List<ComparisonCompanyMetaDto> Companies,
    List<Dictionary<string, object>> NormalizedPriceSeries,
    List<Dictionary<string, object>> Indexed100PriceSeries,
    List<Dictionary<string, object>> FinancialSeries
);