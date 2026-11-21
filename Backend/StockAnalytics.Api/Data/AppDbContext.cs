using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<IntradayQuote> IntradayQuotes => Set<IntradayQuote>();
    public DbSet<HistoricalCandle> HistoricalCandles => Set<HistoricalCandle>();
    public DbSet<FinancialReport> FinancialReports => Set<FinancialReport>();
    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<Watchlist> Watchlists => Set<Watchlist>();
    public DbSet<WatchlistItem> WatchlistItems => Set<WatchlistItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Company>(entity =>
        {
            entity.HasIndex(c => c.Ticker).IsUnique();
            entity.HasIndex(c => c.Sector);
            entity.HasIndex(c => c.IsIndex);
        });

        modelBuilder.Entity<IntradayQuote>(entity =>
        {
            entity.HasIndex(q => new { q.CompanyId, q.Timestamp }).IsUnique();

            entity.HasOne(q => q.Company)
                  .WithMany(c => c.IntradayQuotes)
                  .HasForeignKey(q => q.CompanyId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HistoricalCandle>(entity =>
        {
            entity.HasIndex(h => new { h.CompanyId, h.Date }).IsUnique();

            entity.HasOne(h => h.Company)
                  .WithMany(c => c.HistoricalCandles)
                  .HasForeignKey(h => h.CompanyId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FinancialReport>(entity =>
        {
            entity.HasIndex(f => new { f.CompanyId, f.PeriodType, f.FiscalYear, f.FiscalQuarter })
                  .IsUnique()
                  .AreNullsDistinct(false);

            entity.HasOne(f => f.Company)
                  .WithMany(c => c.FinancialReports)
                  .HasForeignKey(f => f.CompanyId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasIndex(u => u.Username).IsUnique();
        });

        modelBuilder.Entity<Watchlist>(entity =>
        {
            entity.HasOne(w => w.User)
                  .WithMany(u => u.Watchlists)
                  .HasForeignKey(w => w.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WatchlistItem>(entity =>
        {
            entity.HasKey(wi => new { wi.WatchlistId, wi.CompanyId });

            entity.HasOne(wi => wi.Watchlist)
                  .WithMany(w => w.Items)
                  .HasForeignKey(wi => wi.WatchlistId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(wi => wi.Company)
                  .WithMany(c => c.WatchlistItems)
                  .HasForeignKey(wi => wi.CompanyId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}