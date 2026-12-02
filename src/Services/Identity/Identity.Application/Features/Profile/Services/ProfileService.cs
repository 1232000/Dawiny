using Dawiny.BuildingBlocks.Results;
using Identity.Application.Abstractions;
using Identity.Application.Features.Profile.DTOs;

namespace Identity.Application.Features.Profile.Services;

public interface IProfileService
{
    Task<Result<ProfileDto>> GetProfileAsync(Guid userId, CancellationToken ct = default);
    Task<Result<ProfileDto>> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default);
    Task<Result> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default);
    Task<Result<AvatarResponse>> UploadAvatarAsync(Guid userId, Stream content, string fileName, CancellationToken ct = default);
    Task<Result> DeleteProfileAsync(Guid userId, CancellationToken ct = default);
}

public sealed class ProfileService(
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IFileStorageService fileStorageService,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork) : IProfileService
{
    public async Task<Result<ProfileDto>> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            return Result.Failure<ProfileDto>(Error.NotFound("Profile.NotFound", "User not found."));

        return Result.Success(new ProfileDto(user.Id, user.FullName, user.Email, user.PhoneNumber, user.AvatarUrl, user.CreatedAt));
    }

    public async Task<Result<ProfileDto>> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            return Result.Failure<ProfileDto>(Error.NotFound("Profile.NotFound", "User not found."));

        if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            var normalizedPhone = request.PhoneNumber.Trim();
            if (!string.Equals(user.PhoneNumber, normalizedPhone, StringComparison.Ordinal) &&
                await userRepository.ExistsByPhoneAsync(normalizedPhone, ct))
            {
                return Result.Failure<ProfileDto>(Error.Conflict("Profile.PhoneExists", "Phone number already in use."));
            }
        }

        user.UpdateProfile(request.FullName, request.PhoneNumber);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new ProfileDto(user.Id, user.FullName, user.Email, user.PhoneNumber, user.AvatarUrl, user.CreatedAt));
    }

    public async Task<Result> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        if (request.NewPassword != request.ConfirmPassword)
            return Result.Failure(Error.Validation("Profile.PasswordMismatch", "Passwords do not match."));

        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            return Result.Failure(Error.NotFound("Profile.NotFound", "User not found."));

        if (!string.IsNullOrEmpty(user.PasswordHash) && !passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
            return Result.Failure(Error.Validation("Profile.WrongPassword", "Current password is incorrect."));

        user.SetPasswordHash(passwordHasher.Hash(request.NewPassword));
        await refreshTokenRepository.RevokeAllForUserAsync(user.Id, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<Result<AvatarResponse>> UploadAvatarAsync(Guid userId, Stream content, string fileName, CancellationToken ct = default)
    {
        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            return Result.Failure<AvatarResponse>(Error.NotFound("Profile.NotFound", "User not found."));

        var avatarUrl = await fileStorageService.SaveAvatarAsync(userId, content, fileName, ct);
        user.SetAvatar(avatarUrl);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new AvatarResponse(avatarUrl));
    }

    public async Task<Result> DeleteProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            return Result.Failure(Error.NotFound("Profile.NotFound", "User not found."));

        user.Deactivate();
        await refreshTokenRepository.RevokeAllForUserAsync(user.Id, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
