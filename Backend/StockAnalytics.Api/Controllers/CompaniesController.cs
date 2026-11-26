using Microsoft.AspNetCore.Mvc;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/companies")]
public class CompaniesController(ICompanyAnalyticsService companyService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<CompanySummaryDto>>> GetCompanies(
        [FromQuery] string? search = null,
        [FromQuery] string? sector = null,
        [FromQuery] bool includeIndices = true,
        CancellationToken ct = default)
        => Ok(await companyService.GetCompaniesAsync(search, sector, includeIndices, ct));

    [HttpGet("screener")]
    public async Task<ActionResult<List<ScreenerItemDto>>> GetScreenerData(CancellationToken ct)
        => Ok(await companyService.GetScreenerDataAsync(ct));

    [HttpGet("{ticker}")]
    public async Task<ActionResult<CompanyProfileResponseDto>> GetCompanyProfile(string ticker, CancellationToken ct)
        => Ok(await companyService.GetCompanyProfileAsync(ticker, ct));

    [HttpGet("{ticker}/chart")]
    public async Task<ActionResult<List<ChartPointDto>>> GetCompanyChart(
        string ticker, [FromQuery] string range = "1y", CancellationToken ct = default)
        => Ok(await companyService.GetCompanyChartAsync(ticker, range, ct));

    [HttpGet("{ticker}/financials")]
    public async Task<ActionResult<List<FinancialReportItemDto>>> GetCompanyFinancials(
        string ticker, [FromQuery] string period = AppConstants.Periods.Quarterly, CancellationToken ct = default)
        => Ok(await companyService.GetCompanyFinancialsAsync(ticker, period, ct));
}