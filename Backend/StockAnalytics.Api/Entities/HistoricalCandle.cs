using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StockAnalytics.Api.Entities;

public class HistoricalCandle
{
    [Key]
    public long Id { get; set; }

    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;

    public DateOnly Date { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal Open { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal High { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal Low { get; set; }

    [Column(TypeName = "decimal(18,4)")]
    public decimal Close { get; set; }

    public long Volume { get; set; }
}