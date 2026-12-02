using Dawiny.BuildingBlocks.Auditing;
using Dawiny.BuildingBlocks.Pagination;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(IdentityDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.Users.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return db.Users.FirstOrDefaultAsync(x => x.Email == normalized, ct);
    }

    public Task<User?> GetByEmailOrPhoneAsync(string identifier, CancellationToken ct = default)
    {
        var normalized = identifier.Trim().ToLowerInvariant();
        return db.Users.FirstOrDefaultAsync(
            x => x.Email == normalized || x.PhoneNumber == identifier.Trim(),
            ct);
    }

    public Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken ct = default)
        => db.Users.FirstOrDefaultAsync(x => x.GoogleId == googleId, ct);

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return db.Users.AnyAsync(x => x.Email == normalized, ct);
    }

    public Task<bool> ExistsByPhoneAsync(string phoneNumber, CancellationToken ct = default)
        => db.Users.AnyAsync(x => x.PhoneNumber == phoneNumber.Trim(), ct);

    public async Task AddAsync(User user, CancellationToken ct = default)
        => await db.Users.AddAsync(user, ct);
}

public sealed class AddressRepository(IdentityDbContext db) : IAddressRepository
{
    public async Task<IReadOnlyList<UserAddress>> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
        => await db.UserAddresses
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.IsDefault)
            .ThenByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public Task<UserAddress?> GetByIdAsync(Guid id, Guid userId, CancellationToken ct = default)
        => db.UserAddresses.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);

    public Task<UserAddress?> GetDefaultByUserIdAsync(Guid userId, CancellationToken ct = default)
        => db.UserAddresses.FirstOrDefaultAsync(x => x.UserId == userId && x.IsDefault, ct);

    public async Task AddAsync(UserAddress address, CancellationToken ct = default)
        => await db.UserAddresses.AddAsync(address, ct);

    public void Remove(UserAddress address)
        => db.UserAddresses.Remove(address);
}

public sealed class RefreshTokenRepository(IdentityDbContext db) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default)
        => db.RefreshTokens
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Token == token, ct);

    public async Task AddAsync(RefreshToken refreshToken, CancellationToken ct = default)
        => await db.RefreshTokens.AddAsync(refreshToken, ct);

    public async Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var tokens = await db.RefreshTokens
            .Where(x => x.UserId == userId && x.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in tokens)
            token.Revoke();
    }
}

public sealed class OtpRepository(IdentityDbContext db) : IOtpRepository
{
    public Task<OtpVerification?> GetLatestActiveAsync(string target, OtpPurpose purpose, CancellationToken ct = default)
    {
        var normalized = target.Trim().ToLowerInvariant();
        return db.OtpVerifications
            .Where(x => x.Target == normalized && x.Purpose == purpose && !x.IsUsed)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public Task<OtpVerification?> GetByResetTokenHashAsync(string resetTokenHash, CancellationToken ct = default)
        => db.OtpVerifications.FirstOrDefaultAsync(x => x.ResetTokenHash == resetTokenHash, ct);

    public async Task AddAsync(OtpVerification otp, CancellationToken ct = default)
        => await db.OtpVerifications.AddAsync(otp, ct);
}

public sealed class AuditLogRepository(IdentityDbContext db) : IAuditLogRepository
{
    public async Task<PagedList<AuditLog>> GetByUserIdAsync(
        Guid userId,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var userIdText = userId.ToString();
        var query = db.AuditLogs
            .Where(x => x.UserId == userId || (x.EntityName == nameof(User) && x.EntityId == userIdText))
            .OrderByDescending(x => x.Timestamp);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedList<AuditLog>(items, pageNumber, pageSize, totalCount);
    }
}
