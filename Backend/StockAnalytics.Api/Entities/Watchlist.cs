using System.ComponentModel.DataAnnotations;

namespace StockAnalytics.Api.Entities;

public class Watchlist
{
    [Key]
    public int Id { get; set; }

    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<WatchlistItem> Items { get; set; } = new List<WatchlistItem>();
}