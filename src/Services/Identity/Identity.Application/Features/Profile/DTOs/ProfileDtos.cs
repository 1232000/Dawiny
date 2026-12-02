namespace Identity.Application.Features.Profile.DTOs;

public sealed record ProfileDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    string? AvatarUrl,
    DateTime CreatedAt);

public sealed record UpdateProfileRequest(
    string FullName,
    string? PhoneNumber);

public sealed record ChangePasswordRequest(
    string CurrentPassword,
    string NewPassword,
    string ConfirmPassword);

public sealed record AvatarResponse(string AvatarUrl);

public sealed record AuditLogDto(
    Guid Id,
    string EntityName,
    string EntityId,
    string Action,
    string? OldValues,
    string? NewValues,
    string? ChangedColumns,
    string? IpAddress,
    DateTime Timestamp);
