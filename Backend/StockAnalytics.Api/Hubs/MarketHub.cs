using Microsoft.AspNetCore.SignalR;

namespace StockAnalytics.Api.Hubs;

public class MarketHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.SendAsync("Connected", new
        {
            Message = "Połączono ze strumieniem danych rynkowych (.NET 10 SignalR).",
            Timestamp = DateTime.UtcNow
        });
        await base.OnConnectedAsync();
    }
}