using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Hubs;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = AppConstants.Roles.Admin)]
public class AdminDataController(HistoricalDataManager historicalManager, IHubContext<MarketHub> hubContext) : ControllerBase
{
    [HttpGet("status")]
    public async Task<ActionResult<AdminSystemStatusDto>> GetSystemStatus(CancellationToken ct)
        => Ok(await historicalManager.GetSystemStatusAsync(ct));

    [HttpPost("sync-history")]
    public ActionResult<SyncTriggerResponseDto> TriggerHistoricalSync(
        [FromQuery] string usProvider = "auto",
        [FromQuery] string plProvider = "auto",
        [FromQuery] bool includeFundamentals = true)
    {
        if (historicalManager.IsSyncRunning)
            throw new InvalidOperationException("Synchronizacja historyczna już trwa w tle.");

        _ = Task.Run(() => historicalManager.SyncHistoricalDataFromApisAsync(
            usProvider, plProvider, includeFundamentals, CancellationToken.None));

        var summary = $"USA: {usProvider.ToUpper()} | GPW: {plProvider.ToUpper()}";
        return Accepted(new SyncTriggerResponseDto(
            $"Rozpoczęto pobieranie danych historycznych w tle ({summary}).",
            summary));
    }

    [HttpDelete("historical-data")]
    public async Task<ActionResult<ActionMessageDto>> ClearHistoricalData(CancellationToken ct)
        => Ok(new ActionMessageDto(await historicalManager.ClearHistoricalDataAsync(ct)));

    [HttpGet("export-snapshot")]
    public async Task<IActionResult> ExportSnapshot(CancellationToken ct)
    {
        var (bytes, fileName) = await historicalManager.ExportSnapshotBytesAsync(ct);
        return File(bytes, "application/json", fileName);
    }

    [HttpPost("import-snapshot")]
    [RequestSizeLimit(100_000_000)]
    public async Task<ActionResult<ActionMessageDto>> ImportSnapshot(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new ArgumentException("Wybierz poprawny plik JSON ze zrzutem bazy danych.");

        await using var stream = file.OpenReadStream();
        var message = await historicalManager.ImportFromSnapshotStreamAsync(stream, ct);
        return Ok(new ActionMessageDto(message));
    }

    [HttpPut("live-settings")]
    public async Task<ActionResult<ActionMessageDto>> UpdateLiveSettings(
        [FromBody] LiveSettingsUpdateDto dto, CancellationToken ct)
    {
        var message = historicalManager.UpdateLiveProviders(dto.UsProvider, dto.PlProvider);
        await hubContext.Clients.All.SendAsync("LiveFeedStatusChanged", new
        {
            LiveFeedEnabled = historicalManager.IsLiveFeedEnabled,
            UsProvider = historicalManager.LiveUsProvider,
            PlProvider = historicalManager.LivePlProvider,
            Timestamp = DateTime.UtcNow
        }, ct);

        return Ok(new ActionMessageDto(message));
    }
}