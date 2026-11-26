using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Data;

public static class DbSeeder
{
    private record SeedCompanyItem(string Ticker, string Name, string Sector, string Currency, bool IsIndex);

    public static async Task InitializeDatabaseAsync(IServiceProvider serviceProvider, ILogger logger)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();

        await dbContext.Database.EnsureCreatedAsync();

        if (!await dbContext.AppUsers.AnyAsync(u => u.Username.ToLower() == "admin"))
        {
            var adminUser = new AppUser
            {
                Username = "admin",
                Role = AppConstants.Roles.Admin,
                CreatedAt = DateTime.UtcNow
            };
            adminUser.PasswordHash = passwordHasher.HashPassword(adminUser, "admin123");

            dbContext.AppUsers.Add(adminUser);
            await dbContext.SaveChangesAsync();
            logger.LogInformation("Utworzono domyślne konto administratora.");
        }

        var seedFilePath = Path.Combine(AppContext.BaseDirectory, "Data", "seed-companies.json");
        if (!File.Exists(seedFilePath))
        {
            logger.LogWarning("Nie znaleziono pliku słownikowego: {Path}", seedFilePath);
            return;
        }

        var seedItems = JsonSerializer.Deserialize<List<SeedCompanyItem>>(
            await File.ReadAllTextAsync(seedFilePath),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (seedItems is null || seedItems.Count == 0) return;

        var existingTickers = await dbContext.Companies
            .Select(c => c.Ticker)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase);

        var newCompanies = seedItems
            .Where(item => !existingTickers.Contains(item.Ticker))
            .Select(item => new Company
            {
                Ticker = item.Ticker,
                Name = item.Name,
                Sector = item.Sector,
                Currency = item.Currency,
                IsIndex = item.IsIndex,
                IsHistoricalDataSynced = false,
                LastUpdated = DateTime.UtcNow
            })
            .ToList();

        if (newCompanies.Count > 0)
        {
            await dbContext.Companies.AddRangeAsync(newCompanies);
            await dbContext.SaveChangesAsync();
            logger.LogInformation("Zainicjalizowano słownik spółek: {Count} nowych podmiotów.", newCompanies.Count);
        }
    }
}