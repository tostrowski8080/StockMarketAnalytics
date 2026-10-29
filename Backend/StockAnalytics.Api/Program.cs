using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Hubs;

var builder = WebApplication.CreateBuilder(args);

// 1. Rejestracja kontekstu bazy danych PostgreSQL (EF Core 10)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. Kontrolery REST API oraz generator OpenAPI 3.1
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// 3. Wbudowany Cache w pamięci RAM
builder.Services.AddMemoryCache();

// 4. Klient HTTP dla Yahoo Finance API
builder.Services.AddHttpClient("YahooFinance", client =>
{
    client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
    client.Timeout = TimeSpan.FromSeconds(30);
});

// 5. SignalR (WebSockets)
builder.Services.AddSignalR();

// 6. Polityka CORS dla aplikacji React SPA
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

// Automatyczna migracja bazy danych i zasilenie słownika spółek przy starcie kontenera
await DbSeeder.InitializeDatabaseAsync(app.Services, app.Logger);

app.MapOpenApi();
app.MapScalarApiReference();

app.UseCors("SpaPolicy");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<MarketHub>("/hubs/market");

// Endpoint kontrolny zwracający status API oraz liczbę spółek w bazie PostgreSQL
app.MapGet("/api/health", async (AppDbContext db) =>
{
    var companiesCount = await db.Companies.CountAsync();
    return Results.Ok(new
    {
        Status = "Healthy",
        Service = $"StockAnalytics.Api (.NET 10.0 LTS) | Spółek w bazie: {companiesCount}",
        ServerTimeUtc = DateTime.UtcNow
    });
});

app.Run();