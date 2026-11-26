using Microsoft.AspNetCore.Mvc;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/comparison")]
public class ComparisonController(IComparisonService comparisonService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ComparisonResponseDto>> CompareCompanies(
        [FromQuery] string tickers = "AAPL,MSFT,NVDA",
        [FromQuery] string range = "1y",
        [FromQuery] string financialPeriod = AppConstants.Periods.Annual,
        CancellationToken ct = default)
        => Ok(await comparisonService.CompareCompaniesAsync(tickers, range, financialPeriod, ct));
}