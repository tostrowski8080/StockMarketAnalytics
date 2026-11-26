using System.ComponentModel.DataAnnotations;

namespace StockAnalytics.Api.Configuration;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required, MinLength(32)]
    public string Key { get; set; } = string.Empty;

    [Required]
    public string Issuer { get; set; } = "StockAnalyticsApi";

    [Required]
    public string Audience { get; set; } = "StockAnalyticsSpa";

    [Range(5, 10080)]
    public int ExpiryMinutes { get; set; } = 240;
}