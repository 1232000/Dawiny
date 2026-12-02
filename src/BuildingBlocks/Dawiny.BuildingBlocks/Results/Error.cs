namespace Dawiny.BuildingBlocks.Results;

public sealed record Error(string Code, string Description, int StatusCode = 400)
{
    public static readonly Error None = new(string.Empty, string.Empty, 200);

    public static Error NotFound(string code, string description) => new(code, description, 404);
    public static Error Conflict(string code, string description) => new(code, description, 409);
    public static Error Unauthorized(string code, string description) => new(code, description, 401);
    public static Error Forbidden(string code, string description) => new(code, description, 403);
    public static Error Validation(string code, string description) => new(code, description, 400);
}
