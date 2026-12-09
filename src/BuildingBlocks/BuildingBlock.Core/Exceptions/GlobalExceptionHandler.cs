using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace BuildingBlock.Core.Exceptions;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string UnexpectedError = "An unexpected error occurred.";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var result = exception switch
        {
            NotFoundException => Message(exception.Message, StatusCodes.Status404NotFound),
            ValidationException => Message(exception.Message, StatusCodes.Status400BadRequest),
            SearchIndexUnavailableException => Unavailable(exception, "Search index is unavailable"),
            ServiceUnavailableException => Unavailable(exception, "Service is unavailable"),
            // Request binding failures carry their own client error status.
            BadHttpRequestException bad => Results.Problem(statusCode: bad.StatusCode),
            _ => Unexpected(exception)
        };

        await result.ExecuteAsync(httpContext);
        return true;
    }

    private static IResult Message(string message, int statusCode) =>
        Results.Json(new { message }, statusCode: statusCode);

    // The reason can name internal hosts or indices, so only the log gets it.
    private IResult Unavailable(Exception exception, string message)
    {
        logger.LogError(exception, "Dependency unavailable");
        return Message(message, StatusCodes.Status503ServiceUnavailable);
    }

    // The exception text can hold internal details, so it goes to the log and not to the client.
    private IResult Unexpected(Exception exception)
    {
        logger.LogError(exception, "Unhandled exception");
        return Results.Problem(UnexpectedError, statusCode: StatusCodes.Status500InternalServerError);
    }
}
