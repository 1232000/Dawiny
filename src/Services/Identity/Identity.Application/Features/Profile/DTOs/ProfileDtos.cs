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
