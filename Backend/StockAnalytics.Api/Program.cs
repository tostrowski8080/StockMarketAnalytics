using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Entities;
using StockAnalytics.Api.Hubs;
using StockAnalytics.Api.Infrastructure;
using StockAnalytics.Api.Services;
using StockAnalytics.Api.Services.Providers;
using StockAnalytics.Api.Workers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<MarketDataOptions>()
    .BindConfiguration(MarketDataOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<JwtOptions>()
    .BindConfiguration(JwtOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? throw new InvalidOperationException("Brak sekcji konfiguracyjnej Jwt w appsettings.json.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSection.Issuer,
            ValidAudience = jwtSection.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSection.Key))
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();

var yahooCookieContainer = new CookieContainer();
builder.Services.AddHttpClient(AppConstants.HttpClients.YahooFinance, client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.Add("User-Agent",
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
    client.DefaultRequestHeaders.Add("Accept", "application/json,text/plain,*/*");
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    CookieContainer = yahooCookieContainer,
    UseCookies = true,
    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
});

builder.Services.AddHttpClient(AppConstants.HttpClients.Stooq, client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.Add("User-Agent",
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
    client.DefaultRequestHeaders.Add("Accept", "text/csv,text/plain,application/csv,*/*");
    client.DefaultRequestHeaders.Add("Accept-Language", "pl-PL,pl;q=0.9,en-US;q=0.8,en;q=0.7");
    client.DefaultRequestHeaders.Add("Referer", "https://stooq.pl/");
});

builder.Services.AddHttpClient(AppConstants.HttpClients.SecEdgar, client =>
{
    client.Timeout = TimeSpan.FromSeconds(25);
    client.DefaultRequestHeaders.Add("User-Agent", "StockAnalyticsThesis/1.0 (student@pk.edu.pl)");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});

builder.Services.AddHttpClient(AppConstants.HttpClients.Alpaca, (sp, client) =>
{
    var opts = sp.GetRequiredService<IOptions<MarketDataOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(15);
    if (opts.IsAlpacaConfigured)
    {
        client.DefaultRequestHeaders.Add("APCA-API-KEY-ID", opts.AlpacaApiKeyId);
        client.DefaultRequestHeaders.Add("APCA-API-SECRET-KEY", opts.AlpacaApiSecretKey);
    }
});

builder.Services.AddSingleton<YahooFinanceService>();
builder.Services.AddSingleton<AlpacaMarketService>();
builder.Services.AddSingleton<StooqMarketService>();
builder.Services.AddSingleton<SecEdgarService>();

builder.Services.AddSingleton<IHistoricalCandleProvider>(sp => sp.GetRequiredService<YahooFinanceService>());
builder.Services.AddSingleton<IHistoricalCandleProvider>(sp => sp.GetRequiredService<StooqMarketService>());
builder.Services.AddSingleton<IHistoricalCandleProvider>(sp => sp.GetRequiredService<AlpacaMarketService>());

builder.Services.AddSingleton<ILiveQuoteProvider>(sp => sp.GetRequiredService<AlpacaMarketService>());
builder.Services.AddSingleton<ILiveQuoteProvider>(sp => sp.GetRequiredService<YahooFinanceService>());
builder.Services.AddSingleton<ILiveQuoteProvider>(sp => sp.GetRequiredService<StooqMarketService>());

builder.Services.AddSingleton<IFundamentalsProvider>(sp => sp.GetRequiredService<YahooFinanceService>());

builder.Services.AddSingleton<HistoricalDataManager>();
builder.Services.AddHostedService<LiveMarketWorker>();

builder.Services.AddScoped<IMarketAnalyticsService, MarketAnalyticsService>();
builder.Services.AddScoped<ICompanyAnalyticsService, CompanyAnalyticsService>();
builder.Services.AddScoped<IComparisonService, ComparisonService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IWatchlistService, WatchlistService>();

builder.Services.AddSignalR();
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

await DbSeeder.InitializeDatabaseAsync(app.Services, app.Logger);

app.UseExceptionHandler();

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
        Service = $"StockAnalytics.Api | Spółek: {companiesCount} | Świec: {candlesCount}",
        ServerTimeUtc = DateTime.UtcNow
    });
});

app.Run();