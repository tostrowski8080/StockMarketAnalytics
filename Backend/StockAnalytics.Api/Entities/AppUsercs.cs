using System.ComponentModel.DataAnnotations;

namespace StockAnalytics.Api.Entities;

public class AppUser
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Watchlist> Watchlists { get; set; } = new List<Watchlist>();
}