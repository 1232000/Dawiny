using Dawiny.BuildingBlocks.Results;
using Identity.Application.Abstractions;
using Identity.Application.Features.Auth.DTOs;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Application.Features.Auth.Services;

public interface IAuthService
{
    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken ct = default);
    Task<Result> LogoutAsync(LogoutRequest request, CancellationToken ct = default);
    Task<Result> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default);
    Task<Result> ResendOtpAsync(ResendOtpRequest request, CancellationToken ct = default);
    Task<Result<VerifyOtpResponse>> VerifyOtpAsync(VerifyOtpRequest request, CancellationToken ct = default);
    Task<Result> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> GoogleLoginAsync(GoogleLoginRequest request, CancellationToken ct = default);
}

public sealed class AuthService(
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IOtpRepository otpRepository,
    IUnitOfWork unitOfWork,
    IJwtProvider jwtProvider,
    IPasswordHasher passwordHasher,
    IOtpService otpService,
    IGoogleAuthService googleAuthService) : IAuthService
{
    private const int MaxOtpAttempts = 5;

    public async Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await userRepository.ExistsByEmailAsync(email, ct))
            return Result.Failure<AuthResponse>(Error.Conflict("Auth.EmailExists", "Email is already registered."));

        if (!string.IsNullOrWhiteSpace(request.PhoneNumber) &&
            await userRepository.ExistsByPhoneAsync(request.PhoneNumber.Trim(), ct))
        {
            return Result.Failure<AuthResponse>(Error.Conflict("Auth.PhoneExists", "Phone number is already registered."));
        }

        var passwordHash = passwordHasher.Hash(request.Password);
        var user = User.Create(request.FullName, email, request.PhoneNumber, passwordHash);

        await userRepository.AddAsync(user, ct);
        var response = await IssueTokensAsync(user, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(response);
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await userRepository.GetByEmailOrPhoneAsync(request.Identifier.Trim(), ct);
        if (user is null || !user.IsActive || string.IsNullOrEmpty(user.PasswordHash))
            return Result.Failure<AuthResponse>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid credentials."));

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
            return Result.Failure<AuthResponse>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid credentials."));

        var response = await IssueTokensAsync(user, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(response);
    }

    public async Task<Result<AuthResponse>> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        var existing = await refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);
        if (existing is null || !existing.IsActive || !existing.User.IsActive)
            return Result.Failure<AuthResponse>(Error.Unauthorized("Auth.InvalidRefreshToken", "Invalid or expired refresh token."));

        existing.Revoke();
        var response = await IssueTokensAsync(existing.User, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(response);
    }

    public async Task<Result> LogoutAsync(LogoutRequest request, CancellationToken ct = default)
    {
        var existing = await refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);
        if (existing is not null && existing.IsActive)
        {
            existing.Revoke();
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    public Task<Result> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
        => SendPasswordResetOtpAsync(request.Email, ct);

    public Task<Result> ResendOtpAsync(ResendOtpRequest request, CancellationToken ct = default)
        => SendPasswordResetOtpAsync(request.Email, ct);

    public async Task<Result<VerifyOtpResponse>> VerifyOtpAsync(VerifyOtpRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var otp = await otpRepository.GetLatestActiveAsync(email, OtpPurpose.ResetPassword, ct);

        if (otp is null || otp.IsUsed || otp.IsExpired())
            return Result.Failure<VerifyOtpResponse>(Error.Validation("Auth.OtpInvalid", "OTP is invalid or expired."));

        if (otp.AttemptsCount >= MaxOtpAttempts)
            return Result.Failure<VerifyOtpResponse>(Error.Forbidden("Auth.OtpLocked", "Too many failed attempts. Please request a new OTP."));

        if (!string.Equals(otp.CodeHash, otpService.Hash(request.Code.Trim()), StringComparison.Ordinal))
        {
            otp.IncrementAttempts();
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Failure<VerifyOtpResponse>(Error.Validation("Auth.OtpIncorrect", "Incorrect OTP code."));
        }

        var resetToken = otpService.GenerateResetToken();
        otp.MarkVerified(otpService.Hash(resetToken));
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new VerifyOtpResponse(resetToken));
    }

    public async Task<Result> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var tokenHash = otpService.Hash(request.ResetToken.Trim());
        var otp = await otpRepository.GetByResetTokenHashAsync(tokenHash, ct);

        if (otp is null || otp.IsUsed || otp.VerifiedAt is null || otp.UserId is null)
            return Result.Failure(Error.Validation("Auth.ResetTokenInvalid", "Invalid or expired reset token."));

        if (DateTime.UtcNow > otp.VerifiedAt.Value.AddMinutes(15))
            return Result.Failure(Error.Validation("Auth.ResetTokenExpired", "Reset token has expired."));

        var user = await userRepository.GetByIdAsync(otp.UserId.Value, ct);
        if (user is null || !user.IsActive)
            return Result.Failure(Error.NotFound("Auth.UserNotFound", "User not found."));

        user.SetPasswordHash(passwordHasher.Hash(request.NewPassword));
        otp.MarkUsed();
        await refreshTokenRepository.RevokeAllForUserAsync(user.Id, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<Result<AuthResponse>> GoogleLoginAsync(GoogleLoginRequest request, CancellationToken ct = default)
    {
        var googleUser = await googleAuthService.ValidateIdTokenAsync(request.IdToken, ct);
        if (googleUser is null)
            return Result.Failure<AuthResponse>(Error.Unauthorized("Auth.GoogleFailed", "Invalid Google token."));

        var user = await userRepository.GetByGoogleIdAsync(googleUser.GoogleId, ct)
                   ?? await userRepository.GetByEmailAsync(googleUser.Email, ct);

        if (user is null)
        {
            user = User.CreateFromGoogle(googleUser.FullName, googleUser.Email, googleUser.GoogleId, googleUser.AvatarUrl);
            await userRepository.AddAsync(user, ct);
        }
        else
        {
            if (!user.IsActive)
                return Result.Failure<AuthResponse>(Error.Forbidden("Auth.UserInactive", "Account is deactivated."));

            if (string.IsNullOrEmpty(user.GoogleId))
                user.LinkGoogle(googleUser.GoogleId);
        }

        var response = await IssueTokensAsync(user, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(response);
    }

    private async Task<Result> SendPasswordResetOtpAsync(string rawEmail, CancellationToken ct)
    {
        var email = rawEmail.Trim().ToLowerInvariant();
        var user = await userRepository.GetByEmailAsync(email, ct);

        // Return success even if email does not exist to prevent user enumeration
        if (user is null || !user.IsActive)
            return Result.Success();

        var code = otpService.GenerateCode();
        var otp = OtpVerification.Create(
            user.Id,
            email,
            otpService.Hash(code),
            OtpPurpose.ResetPassword,
            DateTime.UtcNow.AddMinutes(10));

        await otpRepository.AddAsync(otp, ct);
        await unitOfWork.SaveChangesAsync(ct);
        await otpService.SendOtpAsync(email, code, ct);

        return Result.Success();
    }

    private async Task<AuthResponse> IssueTokensAsync(User user, CancellationToken ct)
    {
        var (accessToken, accessExp) = jwtProvider.GenerateAccessToken(user);
        var (refreshTokenValue, refreshExp) = jwtProvider.GenerateRefreshToken();

        var refreshToken = RefreshToken.Create(user.Id, refreshTokenValue, refreshExp);
        await refreshTokenRepository.AddAsync(refreshToken, ct);

        return new AuthResponse(
            accessToken,
            accessExp,
            refreshTokenValue,
            new UserSummaryDto(user.Id, user.FullName, user.Email, user.PhoneNumber, user.AvatarUrl));
    }
}
