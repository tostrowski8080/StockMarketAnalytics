using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace StockAnalytics.Api.Infrastructure;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            ArgumentException argEx => (StatusCodes.Status400BadRequest, "Nieprawidłowe żądanie", argEx.Message),
            UnauthorizedAccessException authEx => (StatusCodes.Status401Unauthorized, "Brak autoryzacji", authEx.Message),
            KeyNotFoundException notFoundEx => (StatusCodes.Status404NotFound, "Nie znaleziono zasobu", notFoundEx.Message),
            InvalidOperationException conflictEx => (StatusCodes.Status409Conflict, "Konflikt operacji", conflictEx.Message),
            _ => (StatusCodes.Status500InternalServerError, "Błąd wewnętrzny serwera", "Wystąpił nieoczekiwany błąd podczas przetwarzania żądania.")
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Nieobsłużony wyjątek podczas żądania {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning("Obsłużony wyjątek ({StatusCode}): {Message}", statusCode, exception.Message);
        }

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };
        problemDetails.Extensions["message"] = detail;

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}