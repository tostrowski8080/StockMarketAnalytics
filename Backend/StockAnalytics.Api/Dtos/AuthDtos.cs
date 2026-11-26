namespace StockAnalytics.Api.Dtos;

public record AuthRequestDto(string Username, string Password);

public record AuthResponseDto(string Token, string Username, string Role, DateTime ExpiresAtUtc);