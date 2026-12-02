using Dawiny.BuildingBlocks.Auditing;
using Dawiny.BuildingBlocks.Common;
using Identity.Domain.Enums;

namespace Identity.Domain.Entities;

public class OtpVerification : BaseEntity
{
    public Guid? UserId { get; private set; }
    public string Target { get; private set; } = string.Empty;

    [AuditIgnore]
    public string CodeHash { get; private set; } = string.Empty;

    public OtpPurpose Purpose { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? VerifiedAt { get; private set; }

    [AuditIgnore]
    public string? ResetTokenHash { get; private set; }
    public bool IsUsed { get; private set; }
    public int AttemptsCount { get; private set; }

    public User? User { get; private set; }

    private OtpVerification() { }

    public static OtpVerification Create(Guid? userId, string target, string codeHash, OtpPurpose purpose, DateTime expiresAt)
    {
        return new OtpVerification
        {
            UserId = userId,
            Target = target.Trim().ToLowerInvariant(),
            CodeHash = codeHash,
            Purpose = purpose,
            ExpiresAt = expiresAt,
            IsUsed = false,
            AttemptsCount = 0
        };
    }

    public bool IsExpired() => DateTime.UtcNow >= ExpiresAt;

    public void IncrementAttempts()
    {
        AttemptsCount++;
        Touch();
    }

    public void MarkVerified(string resetTokenHash)
    {
        VerifiedAt = DateTime.UtcNow;
        ResetTokenHash = resetTokenHash;
        Touch();
    }

    public void MarkUsed()
    {
        IsUsed = true;
        Touch();
    }
}
