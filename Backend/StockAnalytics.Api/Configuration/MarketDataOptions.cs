using System.ComponentModel.DataAnnotations;

namespace StockAnalytics.Api.Configuration;

public class MarketDataOptions
{
    public const string SectionName = "MarketData";

    [Required]
    public string StartupHistoricalMode { get; set; } = "FromFile";

    [Required]
    public string SnapshotFileName { get; set; } = "initial-historical-snapshot.json";

    [Range(5, 3600)]
    public int PollingIntervalSeconds { get; set; } = 12;

    [Range(1, 20)]
    public int InitialBackfillYears { get; set; } = 5;

    public string AlpacaApiKeyId { get; set; } = string.Empty;
    public string AlpacaApiSecretKey { get; set; } = string.Empty;
    public string StooqApiKey { get; set; } = string.Empty;

    public bool IsAlpacaConfigured =>
        !string.IsNullOrWhiteSpace(AlpacaApiKeyId) &&
        !string.IsNullOrWhiteSpace(AlpacaApiSecretKey);
}