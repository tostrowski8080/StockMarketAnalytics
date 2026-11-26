namespace StockAnalytics.Api.Dtos;

public record WatchlistCreateUpdateDto(string Name);

public record WatchlistRenameResponseDto(int Id, string Name);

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