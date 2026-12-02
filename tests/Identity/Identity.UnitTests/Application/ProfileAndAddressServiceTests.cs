using Dawiny.BuildingBlocks.Auditing;
using Dawiny.BuildingBlocks.Pagination;
using FluentAssertions;
using Identity.Application.Abstractions;
using Identity.Application.Features.Addresses.DTOs;
using Identity.Application.Features.Addresses.Services;
using Identity.Application.Features.Profile.DTOs;
using Identity.Application.Features.Profile.Services;
using Identity.Domain.Entities;
using NSubstitute;
using Xunit;

namespace Identity.UnitTests.Application;

public sealed class ProfileAndAddressServiceTests
{
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshRepo = Substitute.For<IRefreshTokenRepository>();
    private readonly IAuditLogRepository _auditRepo = Substitute.For<IAuditLogRepository>();
    private readonly IFileStorageService _storage = Substitute.For<IFileStorageService>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly IAddressRepository _addrRepo = Substitute.For<IAddressRepository>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();

    private ProfileService CreateProfileSut()
        => new(_userRepo, _refreshRepo, _auditRepo, _storage, _hasher, _uow);

    [Fact]
    public async Task UpdateProfileAsync_WhenPhoneTakenByAnotherUser_ShouldReturnConflict()
    {
        var user = User.Create("Sara", "sara@dawiny.com", "+201000000001", "hash");
        _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _userRepo.ExistsByPhoneAsync("+201000000002", Arg.Any<CancellationToken>()).Returns(true);

        var sut = CreateProfileSut();

        var result = await sut.UpdateProfileAsync(user.Id, new UpdateProfileRequest("Sara Updated", "+201000000002"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Profile.PhoneExists");
        result.Error.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenCurrentPasswordWrong_ShouldFail()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "current-hash");
        _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _hasher.Verify("wrong-current", "current-hash").Returns(false);

        var sut = CreateProfileSut();

        var result = await sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest("wrong-current", "NewPass@123", "NewPass@123"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Profile.WrongPassword");
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenValid_ShouldUpdateHashAndRevokeTokens()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "current-hash");
        _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _hasher.Verify("OldPass@123", "current-hash").Returns(true);
        _hasher.Hash("NewPass@123").Returns("new-hash");

        var sut = CreateProfileSut();

        var result = await sut.ChangePasswordAsync(user.Id, new ChangePasswordRequest("OldPass@123", "NewPass@123", "NewPass@123"));

        result.IsSuccess.Should().BeTrue();
        user.PasswordHash.Should().Be("new-hash");
        await _refreshRepo.Received(1).RevokeAllForUserAsync(user.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAvatarAsync_ShouldSaveFileAndUpdateAvatarUrl()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "hash");
        user.SetAvatar("/avatars/old.png");
        _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _storage.SaveAvatarAsync(user.Id, Arg.Any<Stream>(), "pic.png", Arg.Any<CancellationToken>())
            .Returns("/avatars/pic.png");

        var sut = CreateProfileSut();

        using var ms = new MemoryStream([1, 2, 3]);
        var result = await sut.UploadAvatarAsync(user.Id, ms, "pic.png");

        result.IsSuccess.Should().BeTrue();
        result.Value.AvatarUrl.Should().Be("/avatars/pic.png");
        user.AvatarUrl.Should().Be("/avatars/pic.png");
        await _storage.Received(1).DeleteAvatarAsync("/avatars/old.png", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAvatarAsync_WhenUserHasAvatar_ShouldClearAndDeleteFile()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "hash");
        user.SetAvatar("/avatars/me.png");
        _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var sut = CreateProfileSut();

        var result = await sut.DeleteAvatarAsync(user.Id);

        result.IsSuccess.Should().BeTrue();
        user.AvatarUrl.Should().BeNull();
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _storage.Received(1).DeleteAvatarAsync("/avatars/me.png", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAvatarAsync_WhenNoAvatarSet_ShouldSucceedWithoutDeletingFile()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "hash");
        _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var sut = CreateProfileSut();

        var result = await sut.DeleteAvatarAsync(user.Id);

        result.IsSuccess.Should().BeTrue();
        await _storage.DidNotReceive().DeleteAvatarAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteProfileAsync_ShouldSoftDeleteUserAndRevokeRefreshTokens()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "hash");
        _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var sut = CreateProfileSut();

        var result = await sut.DeleteProfileAsync(user.Id);

        result.IsSuccess.Should().BeTrue();
        user.IsDeleted.Should().BeTrue();
        user.IsActive.Should().BeFalse();
        await _refreshRepo.Received(1).RevokeAllForUserAsync(user.Id, Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAddressAsync_WhenFirstAddress_ShouldAutomaticallyBeDefault()
    {
        var userId = Guid.NewGuid();
        _addrRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(Array.Empty<UserAddress>());

        var sut = new AddressService(_addrRepo, _uow);

        var result = await sut.CreateAsync(
            userId,
            new CreateAddressRequest("123 St", 31.2, 29.9, "B1", "1", "2", "Main", null, IsDefault: false));

        result.IsSuccess.Should().BeTrue();
        result.Value.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task SetDefaultAddressAsync_ShouldSwitchDefaultToTarget()
    {
        var userId = Guid.NewGuid();
        var addr1 = UserAddress.Create(userId, "Addr 1", 31.2, 29.9, "B1", "1", "1", "S1", null, true);
        var addr2 = UserAddress.Create(userId, "Addr 2", 31.3, 29.8, "B2", "2", "2", "S2", null, false);
        _addrRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(new[] { addr1, addr2 });

        var sut = new AddressService(_addrRepo, _uow);

        var result = await sut.SetDefaultAsync(userId, addr2.Id);

        result.IsSuccess.Should().BeTrue();
        addr1.IsDefault.Should().BeFalse();
        addr2.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteAddressAsync_WhenDeletingDefault_ShouldPromoteNextAddress()
    {
        var userId = Guid.NewGuid();
        var first = UserAddress.Create(userId, "Addr 1", 31.2, 29.9, "B1", "1", "1", "S1", null, true);
        var second = UserAddress.Create(userId, "Addr 2", 31.3, 29.8, "B2", "2", "2", "S2", null, false);

        _addrRepo.GetByIdAsync(first.Id, userId, Arg.Any<CancellationToken>()).Returns(first);
        _addrRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(new[] { first, second });

        var sut = new AddressService(_addrRepo, _uow);

        var result = await sut.DeleteAsync(userId, first.Id);

        result.IsSuccess.Should().BeTrue();
        _addrRepo.Received(1).Remove(first);
        second.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task GetAuditLogsAsync_ShouldClampPaginationAndMapDtos()
    {
        var userId = Guid.NewGuid();
        var log = AuditLog.Create(userId, "sara@dawiny.com", "User", userId.ToString(), "Updated", null, "{}", "[]", "127.0.0.1");
        _auditRepo.GetByUserIdAsync(userId, 1, 100, Arg.Any<CancellationToken>())
            .Returns(new PagedList<AuditLog>(new[] { log }, 1, 100, 1));

        var sut = CreateProfileSut();

        var result = await sut.GetAuditLogsAsync(userId, pageNumber: -5, pageSize: 500);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageNumber.Should().Be(1);
        result.Value.PageSize.Should().Be(100);
        result.Value.Items.Should().ContainSingle(x => x.Id == log.Id && x.Action == "Updated");
    }
}
