using Microsoft.AspNetCore.SignalR;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Hubs;

public class MarketHub(HistoricalDataManager historicalManager) : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.SendAsync("Connected", new
        {
            Message = "Połączono ze strumieniem danych rynkowych.",
            LiveFeedEnabled = historicalManager.IsLiveFeedEnabled,
            UsProvider = historicalManager.LiveUsProvider,
            PlProvider = historicalManager.LivePlProvider,
            Timestamp = DateTime.UtcNow
        });
        await base.OnConnectedAsync();
    }
}