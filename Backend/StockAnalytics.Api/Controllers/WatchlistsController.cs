using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/watchlists")]
[Authorize]
public class WatchlistsController(IWatchlistService watchlistService) : ControllerBase
{
    private int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) ? id : 0;

    [HttpGet]
    public async Task<ActionResult<List<WatchlistDto>>> GetUserWatchlists(CancellationToken ct)
        => Ok(await watchlistService.GetUserWatchlistsAsync(CurrentUserId, ct));

    [HttpPost]
    public async Task<ActionResult<WatchlistDto>> CreateWatchlist([FromBody] WatchlistCreateUpdateDto dto, CancellationToken ct)
        => Ok(await watchlistService.CreateWatchlistAsync(CurrentUserId, dto.Name, ct));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<WatchlistRenameResponseDto>> RenameWatchlist(int id, [FromBody] WatchlistCreateUpdateDto dto, CancellationToken ct)
        => Ok(await watchlistService.RenameWatchlistAsync(CurrentUserId, id, dto.Name, ct));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteWatchlist(int id, CancellationToken ct)
    {
        await watchlistService.DeleteWatchlistAsync(CurrentUserId, id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/items/{ticker}")]
    public async Task<ActionResult<ActionMessageDto>> AddCompanyToWatchlist(int id, string ticker, CancellationToken ct)
        => Ok(new ActionMessageDto(await watchlistService.AddCompanyAsync(CurrentUserId, id, ticker, ct)));

    [HttpDelete("{id:int}/items/{ticker}")]
    public async Task<IActionResult> RemoveCompanyFromWatchlist(int id, string ticker, CancellationToken ct)
    {
        await watchlistService.RemoveCompanyAsync(CurrentUserId, id, ticker, ct);
        return NoContent();
    }
}