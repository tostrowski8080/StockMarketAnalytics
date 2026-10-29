using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StockAnalytics.Api.Entities;

public class Company
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string Ticker { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Sector { get; set; } = string.Empty;

    [Required]
    [MaxLength(10)]
    public string Currency { get; set; } = "USD";

    public bool IsIndex { get; set; }

    public long SharesOutstanding { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal CurrentPrice { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal PreviousClose { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal DailyOpen { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal DailyHigh { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal DailyLow { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal DailyChangePct { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal WeeklyChangePct { get; set; }

    public long DailyVolume { get; set; }

    public long WeeklyVolume { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DailyTurnover { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal MarketCap { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal? PeRatio { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal? PbRatio { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal? EvToEbitda { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal? DividendYield { get; set; }

    public bool IsHistoricalDataSynced { get; set; }

    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

    public ICollection<IntradayQuote> IntradayQuotes { get; set; } = new List<IntradayQuote>();
    public ICollection<HistoricalCandle> HistoricalCandles { get; set; } = new List<HistoricalCandle>();
    public ICollection<FinancialReport> FinancialReports { get; set; } = new List<FinancialReport>();
    public ICollection<WatchlistItem> WatchlistItems { get; set; } = new List<WatchlistItem>();
}