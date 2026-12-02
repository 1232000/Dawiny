using Dawiny.BuildingBlocks.Auditing;
using Dawiny.BuildingBlocks.Common;

namespace Identity.Domain.Entities;

public class User : BaseEntity, ISoftDeletable
{
    public string FullName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }

    [AuditIgnore]
    public string? PasswordHash { get; private set; }

    public string? GoogleId { get; private set; }
    public string? AvatarUrl { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    public ICollection<UserAddress> Addresses { get; private set; } = new List<UserAddress>();
    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();
    public ICollection<OtpVerification> OtpVerifications { get; private set; } = new List<OtpVerification>();

    private User() { }

    public static User Create(string fullName, string email, string? phoneNumber, string? passwordHash)
    {
        return new User
        {
            FullName = fullName.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
            PasswordHash = passwordHash,
            IsActive = true
        };
    }

    public static User CreateFromGoogle(string fullName, string email, string googleId, string? avatarUrl)
    {
        return new User
        {
            FullName = fullName.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            GoogleId = googleId,
            AvatarUrl = avatarUrl,
            IsActive = true
        };
    }

    public void UpdateProfile(string fullName, string? phoneNumber)
    {
        FullName = fullName.Trim();
        PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
        Touch();
    }

    public void SetPasswordHash(string passwordHash)
    {
        PasswordHash = passwordHash;
        Touch();
    }

    public void SetAvatar(string avatarUrl)
    {
        AvatarUrl = avatarUrl;
        Touch();
    }

    public void ClearAvatar()
    {
        AvatarUrl = null;
        Touch();
    }

    public void LinkGoogle(string googleId)
    {
        GoogleId = googleId;
        Touch();
    }

    public void SoftDelete()
    {
        if (IsDeleted)
            return;

        IsDeleted = true;
        DeletedAt = DateTime.UtcNow;
        IsActive = false;
        Touch();
    }
}
