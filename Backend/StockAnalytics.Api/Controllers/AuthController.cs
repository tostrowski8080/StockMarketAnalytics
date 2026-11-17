using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StockAnalytics.Api.Data;
using StockAnalytics.Api.Entities;
using StockAnalytics.Api.Services;

namespace StockAnalytics.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, IConfiguration configuration) : ControllerBase
{
    private readonly PasswordHasher<AppUser> _passwordHasher = new();

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] AuthRequestDto request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { Message = "Podaj adres e-mail oraz hasło." });

        if (request.Password.Length < 6)
            return BadRequest(new { Message = "Hasło musi mieć co najmniej 6 znaków." });

        var emailNormalized = request.Email.Trim().ToLowerInvariant();
        bool exists = await db.AppUsers.AnyAsync(u => u.Email.ToLower() == emailNormalized, ct);
        if (exists)
            return Conflict(new { Message = "Użytkownik o podanym adresie e-mail już istnieje." });

        var user = new AppUser
        {
            Email = emailNormalized,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        db.AppUsers.Add(user);
        await db.SaveChangesAsync(ct);

        // Automatyczne utworzenie domyślnej listy obserwowanych na start
        var defaultWatchlist = new Watchlist
        {
            UserId = user.Id,
            Name = "Moje obserwowane spółki",
            CreatedAt = DateTime.UtcNow
        };
        db.Watchlists.Add(defaultWatchlist);
        await db.SaveChangesAsync(ct);

        var defaultStocks = await db.Companies
            .Where(c => c.Ticker == "AAPL" || c.Ticker == "NVDA" || c.Ticker == "PKO.WA" || c.Ticker == "CDR.WA")
            .ToListAsync(ct);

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

        return Ok(GenerateJwtToken(user));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] AuthRequestDto request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { Message = "Podaj adres e-mail oraz hasło." });

        var emailNormalized = request.Email.Trim().ToLowerInvariant();
        var user = await db.AppUsers.FirstOrDefaultAsync(u => u.Email.ToLower() == emailNormalized, ct);
        if (user is null)
            return Unauthorized(new { Message = "Nieprawidłowy adres e-mail lub hasło." });

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
            return Unauthorized(new { Message = "Nieprawidłowy adres e-mail lub hasło." });

        return Ok(GenerateJwtToken(user));
    }

    private AuthResponseDto GenerateJwtToken(AppUser user)
    {
        var key = configuration["Jwt:Key"] ?? "KluczPodpisujacyTokenyJwtDlaPracyInzynierskiejMin32Znaki!";
        var issuer = configuration["Jwt:Issuer"] ?? "StockAnalyticsApi";
        var audience = configuration["Jwt:Audience"] ?? "StockAnalyticsSpa";
        int expiryMinutes = configuration.GetValue<int>("Jwt:ExpiryMinutes", 240);

        var expiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email)
        };

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var tokenDescriptor = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials
        );

        var tokenString = new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
        return new AuthResponseDto(tokenString, user.Email, expiresAt);
    }
}