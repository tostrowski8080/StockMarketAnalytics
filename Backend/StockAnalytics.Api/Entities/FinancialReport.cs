using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StockAnalytics.Api.Entities;

public class FinancialReport
{
    [Key]
    public int Id { get; set; }

    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;

    [Required]
    [MaxLength(5)]
    public string PeriodType { get; set; } = "Q";

    public int FiscalYear { get; set; }

    public int? FiscalQuarter { get; set; }

    public DateOnly ReportDate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Revenue { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal NetIncome { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Ebitda { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalDebt { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal CashAndEquiv { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalEquity { get; set; }
}