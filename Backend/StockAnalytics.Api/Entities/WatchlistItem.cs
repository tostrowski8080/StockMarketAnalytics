namespace StockAnalytics.Api.Entities;

public class WatchlistItem
{
    public int WatchlistId { get; set; }
    public Watchlist Watchlist { get; set; } = null!;

    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}