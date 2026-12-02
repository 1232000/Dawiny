using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Identity.API.Middleware;

public sealed class GlobalExceptionMiddleware(
    RequestDelegate next,
    ILogger<GlobalExceptionMiddleware> logger,
    IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogWarning(ex, "Unauthorized access.");
            await WriteProblemAsync(context, HttpStatusCode.Unauthorized, "Unauthorized", ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception occurred.");
            var detail = environment.IsDevelopment()
                ? ex.InnerException?.Message ?? ex.Message
                : "An unexpected error occurred.";

            await WriteProblemAsync(
                context,
                HttpStatusCode.InternalServerError,
                "Server.Error",
                detail);
        }
    }

    private static Task WriteProblemAsync(
        HttpContext context,
        HttpStatusCode statusCode,
        string title,
        string detail)
    {
        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = (int)statusCode,
            Title = title,
            Detail = detail
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }
}
