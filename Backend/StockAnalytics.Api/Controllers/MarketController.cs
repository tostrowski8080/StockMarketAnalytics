using Microsoft.AspNetCore.Mvc;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/market")]
public class MarketController(IMarketAnalyticsService marketService) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<MarketOverviewResponseDto>> GetMarketOverview(CancellationToken ct)
        => Ok(await marketService.GetMarketOverviewAsync(ct));

    [HttpGet("rankings")]
    public async Task<ActionResult<MarketRankingsResponseDto>> GetRankings(
        [FromQuery] string period = "1d",
        [FromQuery] string market = "ALL",
        [FromQuery] int limit = 15,
        CancellationToken ct = default)
        => Ok(await marketService.GetRankingsAsync(period, market, limit, ct));
}