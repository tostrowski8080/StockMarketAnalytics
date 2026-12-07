using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services;

public interface IWatchlistService
{
    Task<List<WatchlistDto>> GetUserWatchlistsAsync(int userId, CancellationToken ct = default);
    Task<WatchlistDto> CreateWatchlistAsync(int userId, string name, CancellationToken ct = default);
    Task<WatchlistRenameResponseDto> RenameWatchlistAsync(int userId, int watchlistId, string name, CancellationToken ct = default);
    Task DeleteWatchlistAsync(int userId, int watchlistId, CancellationToken ct = default);
    Task<string> AddCompanyAsync(int userId, int watchlistId, string ticker, CancellationToken ct = default);
    Task RemoveCompanyAsync(int userId, int watchlistId, string ticker, CancellationToken ct = default);
}

public class WatchlistService(AppDbContext db) : IWatchlistService
{
    public async Task<List<WatchlistDto>> GetUserWatchlistsAsync(int userId, CancellationToken ct = default)
    {
        var watchlists = await db.Watchlists
            .AsNoTracking()
            .Where(w => w.UserId == userId)
            .Include(w => w.Items)
                .ThenInclude(i => i.Company)
            .OrderBy(w => w.Id)
            .ToListAsync(ct);

        return watchlists.Select(w =>
        {
            var items = w.Items
                .OrderBy(i => i.Company.Ticker)
                .Select(i => new WatchlistItemDto(
                    i.Company.Ticker, i.Company.Name, i.Company.Sector, i.Company.Currency,
                    i.Company.CurrentPrice, i.Company.DailyChangePct, i.Company.WeeklyChangePct,
                    i.Company.DailyVolume, i.Company.DailyTurnover, i.Company.PeRatio, i.AddedAt))
                .ToList();

            decimal avgDaily = items.Count > 0 ? Math.Round(items.Average(x => x.DailyChangePct), 2) : 0m;
            decimal avgWeekly = items.Count > 0 ? Math.Round(items.Average(x => x.WeeklyChangePct), 2) : 0m;

            return new WatchlistDto(w.Id, w.Name, w.CreatedAt, avgDaily, avgWeekly, items);
        }).ToList();
    }

    public async Task<WatchlistDto> CreateWatchlistAsync(int userId, string name, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Nazwa listy nie może być pusta.");
        var trimmed = name.Trim();
        if (trimmed.Length > 100)
            throw new ArgumentException("Nazwa listy może mieć maksymalnie 100 znaków.");

        var watchlist = new Watchlist
        {
            UserId = userId,
            Name = name.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        db.Watchlists.Add(watchlist);
        await db.SaveChangesAsync(ct);

        return new WatchlistDto(watchlist.Id, watchlist.Name, watchlist.CreatedAt, 0m, 0m, []);
    }

    public async Task<WatchlistRenameResponseDto> RenameWatchlistAsync(int userId, int watchlistId, string name, CancellationToken ct = default)
    {
        var watchlist = await FindWatchlistOrThrowAsync(userId, watchlistId, ct);
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Nazwa listy nie może być pusta.");
        var trimmed = name.Trim();
        if (trimmed.Length > 100)
            throw new ArgumentException("Nazwa listy może mieć maksymalnie 100 znaków.");
        watchlist.Name = trimmed;
        await db.SaveChangesAsync(ct);

        return new WatchlistRenameResponseDto(watchlist.Id, watchlist.Name);
    }

    public async Task DeleteWatchlistAsync(int userId, int watchlistId, CancellationToken ct = default)
    {
        var watchlist = await FindWatchlistOrThrowAsync(userId, watchlistId, ct);
        db.Watchlists.Remove(watchlist);
        await db.SaveChangesAsync(ct);
    }

    public async Task<string> AddCompanyAsync(int userId, int watchlistId, string ticker, CancellationToken ct = default)
    {
        var watchlist = await FindWatchlistOrThrowAsync(userId, watchlistId, ct);
        var decodedTicker = Uri.UnescapeDataString(ticker);
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Ticker.ToLower() == decodedTicker.ToLower(), ct)
            ?? throw new KeyNotFoundException($"Nie znaleziono spółki {decodedTicker}.");

        bool alreadyInList = await db.WatchlistItems.AnyAsync(wi => wi.WatchlistId == watchlistId && wi.CompanyId == company.Id, ct);
        if (!alreadyInList)
        {
            db.WatchlistItems.Add(new WatchlistItem
            {
                WatchlistId = watchlistId,
                CompanyId = company.Id,
                AddedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }

        return $"Dodano {company.Ticker} do listy {watchlist.Name}.";
    }

    public async Task RemoveCompanyAsync(int userId, int watchlistId, string ticker, CancellationToken ct = default)
    {
        _ = await FindWatchlistOrThrowAsync(userId, watchlistId, ct);
        var decodedTicker = Uri.UnescapeDataString(ticker);
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Ticker.ToLower() == decodedTicker.ToLower(), ct)
            ?? throw new KeyNotFoundException($"Nie znaleziono spółki {decodedTicker}.");

        var item = await db.WatchlistItems.FirstOrDefaultAsync(wi => wi.WatchlistId == watchlistId && wi.CompanyId == company.Id, ct);
        if (item is not null)
        {
            db.WatchlistItems.Remove(item);
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task<Watchlist> FindWatchlistOrThrowAsync(int userId, int watchlistId, CancellationToken ct) =>
        await db.Watchlists.FirstOrDefaultAsync(w => w.Id == watchlistId && w.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Nie znaleziono wybranej listy obserwowanych.");
}