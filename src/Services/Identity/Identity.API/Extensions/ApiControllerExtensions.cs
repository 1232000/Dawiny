using System.Security.Claims;
using Dawiny.BuildingBlocks.Results;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace Identity.API.Extensions;

public static class ApiControllerExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? user.FindFirstValue("sub");

        return Guid.TryParse(raw, out var id)
            ? id
            : throw new UnauthorizedAccessException("User identifier claim is missing.");
    }

    public static IActionResult ToActionResult(this Result result)
    {
        if (result.IsSuccess)
            return new NoContentResult();

        return ToProblemResult(result.Error);
    }

    public static IActionResult ToActionResult<T>(this Result<T> result)
    {
        if (result.IsSuccess)
            return new OkObjectResult(result.Value);

        return ToProblemResult(result.Error);
    }

    public static async Task<IActionResult?> ValidateRequestAsync<T>(
        this IValidator<T> validator,
        T model,
        CancellationToken ct)
    {
        var validationResult = await validator.ValidateAsync(model, ct);
        if (validationResult.IsValid)
            return null;

        var errors = validationResult.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

        return new BadRequestObjectResult(new ValidationProblemDetails(errors)
        {
            Title = "Validation failed",
            Status = StatusCodes.Status400BadRequest
        });
    }

    private static ObjectResult ToProblemResult(Error error)
    {
        var problem = new ProblemDetails
        {
            Title = error.Code,
            Detail = error.Description,
            Status = error.StatusCode
        };

        return new ObjectResult(problem) { StatusCode = error.StatusCode };
    }
}
