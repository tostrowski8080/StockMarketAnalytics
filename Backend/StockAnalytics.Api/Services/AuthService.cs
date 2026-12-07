using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services;

public interface IAuthService
{
    Task<AuthResponseDto> RegisterAsync(AuthRequestDto request, CancellationToken ct = default);
    Task<AuthResponseDto> LoginAsync(AuthRequestDto request, CancellationToken ct = default);
}

public class AuthService(
    AppDbContext db,
    IPasswordHasher<AppUser> passwordHasher,
    IOptions<JwtOptions> jwtOptions) : IAuthService
{
    public async Task<AuthResponseDto> RegisterAsync(AuthRequestDto request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            throw new ArgumentException("Podaj nazwę użytkownika oraz hasło.");

        var usernameClean = request.Username.Trim();
        if (usernameClean.Length < 3)
            throw new ArgumentException("Nazwa użytkownika musi mieć co najmniej 3 znaki.");
        if (request.Password.Length < 4)
            throw new ArgumentException("Hasło musi mieć co najmniej 4 znaki.");
        if (usernameClean.Length > 100)
            throw new ArgumentException("Nazwa użytkownika może mieć maksymalnie 100 znaków.");
        if (request.Password.Length > 128)
            throw new ArgumentException("Hasło może mieć maksymalnie 128 znaków.");

        bool exists = await db.AppUsers.AnyAsync(u => u.Username.ToLower() == usernameClean.ToLower(), ct);
        if (exists)
            throw new InvalidOperationException("Ta nazwa użytkownika jest już zajęta.");

        var user = new AppUser
        {
            Username = usernameClean,
            Role = AppConstants.Roles.User,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        db.AppUsers.Add(user);
        await db.SaveChangesAsync(ct);

        await CreateDefaultWatchlistAsync(user.Id, ct);
        return GenerateJwtToken(user);
    }

    public async Task<AuthResponseDto> LoginAsync(AuthRequestDto request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            throw new ArgumentException("Podaj nazwę użytkownika oraz hasło.");

        var usernameClean = request.Username.Trim().ToLowerInvariant();
        var user = await db.AppUsers.FirstOrDefaultAsync(u => u.Username.ToLower() == usernameClean, ct);

        if (user is null || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            throw new UnauthorizedAccessException("Nieprawidłowy login lub hasło.");

        return GenerateJwtToken(user);
    }

    private async Task CreateDefaultWatchlistAsync(int userId, CancellationToken ct)
    {
        var defaultWatchlist = new Watchlist
        {
            UserId = userId,
            Name = "Moje obserwowane spółki",
            CreatedAt = DateTime.UtcNow
        };
        db.Watchlists.Add(defaultWatchlist);
        await db.SaveChangesAsync(ct);

        string[] starterTickers = ["AAPL", "NVDA", "PKO.WA", "CDR.WA"];
        var defaultStocks = await db.Companies.Where(c => starterTickers.Contains(c.Ticker)).ToListAsync(ct);

        foreach (var s in defaultStocks)
        {
            db.WatchlistItems.Add(new WatchlistItem
            {
                WatchlistId = defaultWatchlist.Id,
                CompanyId = s.Id,
                AddedAt = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync(ct);
    }

    private AuthResponseDto GenerateJwtToken(AppUser user)
    {
        var opts = jwtOptions.Value;
        var expiresAt = DateTime.UtcNow.AddMinutes(opts.ExpiryMinutes);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opts.Key));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var tokenDescriptor = new JwtSecurityToken(
            issuer: opts.Issuer,
            audience: opts.Audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials
        );

        return new AuthResponseDto(
            new JwtSecurityTokenHandler().WriteToken(tokenDescriptor),
            user.Username,
            user.Role,
            expiresAt);
    }
}