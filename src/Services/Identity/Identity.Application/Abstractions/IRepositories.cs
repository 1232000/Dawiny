using Dawiny.BuildingBlocks.Auditing;
using Dawiny.BuildingBlocks.Pagination;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<User?> GetByEmailOrPhoneAsync(string identifier, CancellationToken ct = default);
    Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken ct = default);
    Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default);
    Task<bool> ExistsByPhoneAsync(string phoneNumber, CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
}

public interface IAddressRepository
{
    Task<IReadOnlyList<UserAddress>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<UserAddress?> GetByIdAsync(Guid id, Guid userId, CancellationToken ct = default);
    Task<UserAddress?> GetDefaultByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task AddAsync(UserAddress address, CancellationToken ct = default);
    void Remove(UserAddress address);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default);
    Task AddAsync(RefreshToken refreshToken, CancellationToken ct = default);
    Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default);
}

public interface IOtpRepository
{
    Task<OtpVerification?> GetLatestActiveAsync(string target, OtpPurpose purpose, CancellationToken ct = default);
    Task<OtpVerification?> GetByResetTokenHashAsync(string resetTokenHash, CancellationToken ct = default);
    Task AddAsync(OtpVerification otp, CancellationToken ct = default);
}

public interface IAuditLogRepository
{
    Task<PagedList<AuditLog>> GetByUserIdAsync(Guid userId, int pageNumber, int pageSize, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
