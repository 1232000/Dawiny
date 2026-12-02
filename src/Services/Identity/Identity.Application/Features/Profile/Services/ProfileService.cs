using Dawiny.BuildingBlocks.Pagination;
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
    Task<Result> DeleteAvatarAsync(Guid userId, CancellationToken ct = default);
    Task<Result> DeleteProfileAsync(Guid userId, CancellationToken ct = default);
    Task<Result<PagedList<AuditLogDto>>> GetAuditLogsAsync(Guid userId, int pageNumber = 1, int pageSize = 20, CancellationToken ct = default);
}

public sealed class ProfileService(
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IAuditLogRepository auditLogRepository,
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

        var oldAvatarUrl = user.AvatarUrl;
        var avatarUrl = await fileStorageService.SaveAvatarAsync(userId, content, fileName, ct);
        user.SetAvatar(avatarUrl);
        await unitOfWork.SaveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(oldAvatarUrl))
            await fileStorageService.DeleteAvatarAsync(oldAvatarUrl, ct);

        return Result.Success(new AvatarResponse(avatarUrl));
    }

    public async Task<Result> DeleteAvatarAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            return Result.Failure(Error.NotFound("Profile.NotFound", "User not found."));

        if (string.IsNullOrWhiteSpace(user.AvatarUrl))
            return Result.Success();

        var oldAvatarUrl = user.AvatarUrl;
        user.ClearAvatar();
        await unitOfWork.SaveChangesAsync(ct);
        await fileStorageService.DeleteAvatarAsync(oldAvatarUrl, ct);

        return Result.Success();
    }

    public async Task<Result> DeleteProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            return Result.Failure(Error.NotFound("Profile.NotFound", "User not found."));

        user.SoftDelete();
        await refreshTokenRepository.RevokeAllForUserAsync(user.Id, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<Result<PagedList<AuditLogDto>>> GetAuditLogsAsync(
        Guid userId,
        int pageNumber = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var logs = await auditLogRepository.GetByUserIdAsync(userId, pageNumber, pageSize, ct);
        var items = logs.Items.Select(x => new AuditLogDto(
            x.Id,
            x.EntityName,
            x.EntityId,
            x.Action,
            x.OldValues,
            x.NewValues,
            x.ChangedColumns,
            x.IpAddress,
            x.Timestamp)).ToList();

        return Result.Success(new PagedList<AuditLogDto>(items, logs.PageNumber, logs.PageSize, logs.TotalCount));
    }
}
