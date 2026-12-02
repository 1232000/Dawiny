using Dawiny.BuildingBlocks.Auditing;
using FluentAssertions;
using Identity.Domain.Entities;
using Xunit;

namespace Identity.UnitTests.Domain;

public sealed class DomainEntitiesTests
{
    [Fact]
    public void User_Create_ShouldNormalizeEmailAndTrimFields()
    {
        var user = User.Create("  Sara Ahmed  ", "  SARA@Dawiny.COM ", " +201012345678 ", "hash");

        user.Id.Should().NotBeEmpty();
        user.FullName.Should().Be("Sara Ahmed");
        user.Email.Should().Be("sara@dawiny.com");
        user.PhoneNumber.Should().Be("+201012345678");
        user.IsActive.Should().BeTrue();
        user.IsDeleted.Should().BeFalse();
        user.DeletedAt.Should().BeNull();
    }

    [Fact]
    public void User_SoftDelete_ShouldSetIsDeletedDeletedAtAndDeactivate()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "hash");

        user.SoftDelete();

        user.IsDeleted.Should().BeTrue();
        user.IsActive.Should().BeFalse();
        user.DeletedAt.Should().NotBeNull();

        var firstDeletedAt = user.DeletedAt;
        user.SoftDelete();
        user.DeletedAt.Should().Be(firstDeletedAt);
    }

    [Fact]
    public void UserAddress_SoftDelete_ShouldClearIsDefaultAndSetDeletedAt()
    {
        var address = UserAddress.Create(
            Guid.NewGuid(),
            "123 Alexandria",
            31.2,
            29.9,
            "B1",
            "2",
            "5",
            "Teseen St",
            null,
            isDefault: true);

        address.SoftDelete();

        address.IsDeleted.Should().BeTrue();
        address.IsDefault.Should().BeFalse();
        address.DeletedAt.Should().NotBeNull();
    }

    [Fact]
    public void RefreshToken_Revoke_ShouldMakeTokenInactive()
    {
        var token = RefreshToken.Create(Guid.NewGuid(), "tok", DateTime.UtcNow.AddDays(7));
        token.IsActive.Should().BeTrue();

        token.Revoke();

        token.IsActive.Should().BeFalse();
        token.RevokedAt.Should().NotBeNull();
    }

    [Fact]
    public void User_ClearAvatar_ShouldResetAvatarUrl()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "hash");
        user.SetAvatar("/avatars/pic.png");

        user.ClearAvatar();

        user.AvatarUrl.Should().BeNull();
    }

    [Fact]
    public void AuditLog_Create_ShouldPopulateFields()
    {
        var userId = Guid.NewGuid();
        var log = AuditLog.Create(
            userId,
            "sara@dawiny.com",
            "User",
            userId.ToString(),
            "Updated",
            "{\"FullName\":\"Old\"}",
            "{\"FullName\":\"New\"}",
            "[\"FullName\"]",
            "127.0.0.1");

        log.Id.Should().NotBeEmpty();
        log.UserId.Should().Be(userId);
        log.UserEmail.Should().Be("sara@dawiny.com");
        log.EntityName.Should().Be("User");
        log.Action.Should().Be("Updated");
        log.IpAddress.Should().Be("127.0.0.1");
    }
}
