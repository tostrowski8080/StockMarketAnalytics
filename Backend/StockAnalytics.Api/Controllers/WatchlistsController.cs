using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Entities;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/watchlists")]
[Authorize]
public class WatchlistsController(AppDbContext db) : ControllerBase
{
    private int GetCurrentUserId()
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(idStr, out int id) ? id : 0;
    }

    [HttpGet]
    public async Task<ActionResult<List<WatchlistDto>>> GetUserWatchlists(CancellationToken ct)
    {
        int userId = GetCurrentUserId();

        var watchlists = await db.Watchlists
            .AsNoTracking()
            .Where(w => w.UserId == userId)
            .Include(w => w.Items)
                .ThenInclude(i => i.Company)
            .OrderBy(w => w.Id)
            .ToListAsync(ct);

        var dtos = watchlists.Select(w =>
        {
            var items = w.Items
                .OrderBy(i => i.Company.Ticker)
                .Select(i => new WatchlistItemDto(
                    Ticker: i.Company.Ticker,
                    Name: i.Company.Name,
                    Sector: i.Company.Sector,
                    Currency: i.Company.Currency,
                    CurrentPrice: i.Company.CurrentPrice,
                    DailyChangePct: i.Company.DailyChangePct,
                    WeeklyChangePct: i.Company.WeeklyChangePct,
                    DailyVolume: i.Company.DailyVolume,
                    DailyTurnover: i.Company.DailyTurnover,
                    PeRatio: i.Company.PeRatio,
                    AddedAt: i.AddedAt
                ))
                .ToList();

            decimal avgDaily = items.Count > 0 ? Math.Round(items.Average(x => x.DailyChangePct), 2) : 0m;
            decimal avgWeekly = items.Count > 0 ? Math.Round(items.Average(x => x.WeeklyChangePct), 2) : 0m;

            return new WatchlistDto(
                Id: w.Id,
                Name: w.Name,
                CreatedAt: w.CreatedAt,
                AvgDailyChangePct: avgDaily,
                AvgWeeklyChangePct: avgWeekly,
                Items: items
            );
        }).ToList();

        return Ok(dtos);
    }

    [HttpPost]
    public async Task<ActionResult<WatchlistDto>> CreateWatchlist(
        [FromBody] WatchlistCreateUpdateDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            return BadRequest(new { Message = "Nazwa listy nie może być pusta." });

        int userId = GetCurrentUserId();
        var watchlist = new Watchlist
        {
            UserId = userId,
            Name = dto.Name.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        db.Watchlists.Add(watchlist);
        await db.SaveChangesAsync(ct);

        return Ok(new WatchlistDto(watchlist.Id, watchlist.Name, watchlist.CreatedAt, 0m, 0m, []));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> RenameWatchlist(
        int id, [FromBody] WatchlistCreateUpdateDto dto, CancellationToken ct)
    {
        int userId = GetCurrentUserId();
        var watchlist = await db.Watchlists.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId, ct);
        if (watchlist is null)
            return NotFound();

        if (!string.IsNullOrWhiteSpace(dto.Name))
        {
            watchlist.Name = dto.Name.Trim();
            await db.SaveChangesAsync(ct);
        }

        return Ok(new { watchlist.Id, watchlist.Name });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteWatchlist(int id, CancellationToken ct)
    {
        int userId = GetCurrentUserId();
        var watchlist = await db.Watchlists.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId, ct);
        if (watchlist is null)
            return NotFound();

        db.Watchlists.Remove(watchlist);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:int}/items/{ticker}")]
    public async Task<IActionResult> AddCompanyToWatchlist(int id, string ticker, CancellationToken ct)
    {
        int userId = GetCurrentUserId();
        var watchlist = await db.Watchlists.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId, ct);
        if (watchlist is null)
            return NotFound(new { Message = "Nie znaleziono wybranej listy obserwowanych." });

        var decodedTicker = Uri.UnescapeDataString(ticker);
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Ticker.ToLower() == decodedTicker.ToLower(), ct);
        if (company is null)
            return NotFound(new { Message = $"Nie znaleziono spółki {decodedTicker}." });

        bool alreadyInList = await db.WatchlistItems
            .AnyAsync(wi => wi.WatchlistId == id && wi.CompanyId == company.Id, ct);

        if (!alreadyInList)
        {
            db.WatchlistItems.Add(new WatchlistItem
            {
                WatchlistId = id,
                CompanyId = company.Id,
                AddedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }

        return Ok(new { Message = $"Dodano {company.Ticker} do listy {watchlist.Name}." });
    }

    [HttpDelete("{id:int}/items/{ticker}")]
    public async Task<IActionResult> RemoveCompanyFromWatchlist(int id, string ticker, CancellationToken ct)
    {
        int userId = GetCurrentUserId();
        var watchlist = await db.Watchlists.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId, ct);
        if (watchlist is null)
            return NotFound();

        var decodedTicker = Uri.UnescapeDataString(ticker);
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Ticker.ToLower() == decodedTicker.ToLower(), ct);
        if (company is null)
            return NotFound();

        var item = await db.WatchlistItems
            .FirstOrDefaultAsync(wi => wi.WatchlistId == id && wi.CompanyId == company.Id, ct);

        if (item is not null)
        {
            db.WatchlistItems.Remove(item);
            await db.SaveChangesAsync(ct);
        }

        return NoContent();
    }
}