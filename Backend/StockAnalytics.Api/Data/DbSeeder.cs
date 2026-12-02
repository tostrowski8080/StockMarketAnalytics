using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        await dbContext.Database.EnsureCreatedAsync();

        await SeedAdminAccountsAsync(dbContext, passwordHasher, configuration, logger);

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

    private static async Task SeedAdminAccountsAsync(
        AppDbContext dbContext,
        IPasswordHasher<AppUser> passwordHasher,
        IConfiguration configuration,
        ILogger logger)
    {
        var adminAccounts = configuration
            .GetSection("AdminAccounts")
            .Get<List<AdminAccountOptions>>() ?? [];

        if (adminAccounts.Count == 0)
        {
            logger.LogWarning("Brak zdefiniowanych kont w sekcji AdminAccounts w konfiguracji.");
            return;
        }

        var existingUsers = await dbContext.AppUsers.ToListAsync();
        var existingByUsername = existingUsers.ToDictionary(u => u.Username, StringComparer.OrdinalIgnoreCase);

        int createdCount = 0;
        bool hasChanges = false;

        foreach (var account in adminAccounts)
        {
            if (string.IsNullOrWhiteSpace(account.Username) || string.IsNullOrWhiteSpace(account.Password))
                continue;

            var normalizedUsername = account.Username.Trim();

            if (existingByUsername.TryGetValue(normalizedUsername, out var existingUser))
            {
                if (!string.Equals(existingUser.Role, AppConstants.Roles.Admin, StringComparison.OrdinalIgnoreCase))
                {
                    existingUser.Role = AppConstants.Roles.Admin;
                    hasChanges = true;
                }
                continue;
            }

            var adminUser = new AppUser
            {
                Username = normalizedUsername,
                Role = AppConstants.Roles.Admin,
                CreatedAt = DateTime.UtcNow
            };
            adminUser.PasswordHash = passwordHasher.HashPassword(adminUser, account.Password);

            dbContext.AppUsers.Add(adminUser);
            existingByUsername[normalizedUsername] = adminUser;
            createdCount++;
            hasChanges = true;
        }

        if (hasChanges)
        {
            await dbContext.SaveChangesAsync();
            if (createdCount > 0)
                logger.LogInformation("Utworzono {Count} kont(a) administratora z pliku konfiguracyjnego.", createdCount);
        }
    }
}