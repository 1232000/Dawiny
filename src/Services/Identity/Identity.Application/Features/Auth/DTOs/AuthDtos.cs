namespace Identity.Application.Features.Auth.DTOs;

public sealed record RegisterRequest(
    string FullName,
    string Email,
    string? PhoneNumber,
    string Password,
    string ConfirmPassword);

public sealed record LoginRequest(
    string Identifier,
    string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken);

public sealed record ForgotPasswordRequest(string Email);

public sealed record VerifyOtpRequest(string Email, string Code);

public sealed record ResendOtpRequest(string Email);

public sealed record ResetPasswordRequest(
    string ResetToken,
    string NewPassword,
    string ConfirmPassword);

public sealed record GoogleLoginRequest(string IdToken);

public sealed record UserSummaryDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    string? AvatarUrl);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    UserSummaryDto User);

public sealed record VerifyOtpResponse(string ResetToken);
