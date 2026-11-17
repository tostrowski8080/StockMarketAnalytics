using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Hubs;
using StockAnalytics.Api.Services;
using StockAnalytics.Api.Workers;

var builder = WebApplication.CreateBuilder(args);

// 1. Kontekst bazy danych PostgreSQL (EF Core 10)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. Kontrolery REST API oraz dokumentacja OpenAPI 3.1
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddMemoryCache();

// 3. Konfiguracja uwierzytelniania JWT Bearer
var jwtKey = builder.Configuration["Jwt:Key"] ?? "KluczPodpisujacyTokenyJwtDlaPracyInzynierskiejMin32Znaki!";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "StockAnalyticsApi";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "StockAnalyticsSpa";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

// 4. Klienty HTTP oraz serwisy dostawców danych giełdowych (Multi-Provider)
builder.Services.AddHttpClient("YahooFinance", client =>
{
    client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
    client.Timeout = TimeSpan.FromSeconds(20);
});

builder.Services.AddSingleton<YahooFinanceService>();
builder.Services.AddSingleton<AlpacaMarketService>();
builder.Services.AddSingleton<StooqMarketService>();
builder.Services.AddSingleton<HistoricalDataManager>();

// 5. Rejestracja workera zbierającego dane w czasie rzeczywistym
builder.Services.AddHostedService<LiveMarketWorker>();

// 6. SignalR (WebSockets)
builder.Services.AddSignalR();

// 7. Polityka CORS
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

// Utworzenie tabel i wczytanie słownika spółek przy starcie
await DbSeeder.InitializeDatabaseAsync(app.Services, app.Logger);

app.MapOpenApi();
app.MapScalarApiReference();

app.UseCors("SpaPolicy");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<MarketHub>("/hubs/market");

app.MapGet("/api/health", async (AppDbContext db) =>
{
    var companiesCount = await db.Companies.CountAsync();
    var candlesCount = await db.HistoricalCandles.CountAsync();
    return Results.Ok(new
    {
        Status = "Healthy",
        Service = $"StockAnalytics.Api (.NET 10 LTS) | Spółek: {companiesCount} | Świec: {candlesCount}",
        ServerTimeUtc = DateTime.UtcNow
    });
});

app.Run();