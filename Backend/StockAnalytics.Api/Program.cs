using Scalar.AspNetCore;
using StockAnalytics.Api.Hubs;

var builder = WebApplication.CreateBuilder(args);

// 1. Kontrolery REST API oraz natywny generator OpenAPI 3.1 w .NET 10
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// 2. Wbudowany Cache w pamięci RAM (dla rankingów 1D/1W oraz podsumowania sesji)
builder.Services.AddMemoryCache();

// 3. Klient HTTP dla Yahoo Finance API
builder.Services.AddHttpClient("YahooFinance", client =>
{
    client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
    client.Timeout = TimeSpan.FromSeconds(30);
});

// 4. SignalR do przesyłania notowań w czasie rzeczywistym (WebSockets)
builder.Services.AddSignalR();

// 5. Polityka CORS dla aplikacji React SPA
builder.Services.AddCors(options =>
{
    options.AddPolicy("SpaPolicy", policy =>
    {
        policy.WithOrigins("http://localhost:3000", "http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

// Wystawienie dokumentacji OpenAPI (/openapi/v1.json) oraz interfejsu graficznego Scalar (/scalar/v1)
app.MapOpenApi();
app.MapScalarApiReference();

app.UseCors("SpaPolicy");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<MarketHub>("/hubs/market");

// Endpoint kontrolny weryfikujący działanie backendu .NET 10
app.MapGet("/api/health", () => Results.Ok(new
{
    Status = "Healthy",
    Service = "StockAnalytics.Api (.NET 10.0 LTS)",
    ServerTimeUtc = DateTime.UtcNow
}));

app.Run();