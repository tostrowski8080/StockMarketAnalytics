namespace StockAnalytics.Api.Dtos;

public record SparklinePointDto(string Time, decimal Price);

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

public record MarketOverviewResponseDto(
    DateTime ServerTimeUtc,
    List<IndexCardDto> Indices,
    MarketBreadthDto Breadth,
    List<SectorTurnoverDto> SectorTurnoverUsd,
    List<SectorTurnoverDto> SectorTurnoverPln,
    List<RankingItemDto> TopTurnoverLeaders
);

public record MarketRankingsResponseDto(
    string Period,
    string Market,
    List<RankingItemDto> TopGainers,
    List<RankingItemDto> TopLosers,
    List<RankingItemDto> MostActive
);