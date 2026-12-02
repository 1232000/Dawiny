using FluentAssertions;
using Identity.Application.Abstractions;
using Identity.Application.Features.Addresses.DTOs;
using Identity.Application.Features.Addresses.Services;
using Identity.Application.Features.Profile.Services;
using Identity.Domain.Entities;
using NSubstitute;
using Xunit;

namespace Identity.UnitTests.Application;

public sealed class ProfileAndAddressServiceTests
{
    [Fact]
    public async Task DeleteProfileAsync_ShouldSoftDeleteUserAndRevokeRefreshTokens()
    {
        var userRepo = Substitute.For<IUserRepository>();
        var refreshRepo = Substitute.For<IRefreshTokenRepository>();
        var storage = Substitute.For<IFileStorageService>();
        var hasher = Substitute.For<IPasswordHasher>();
        var uow = Substitute.For<IUnitOfWork>();

        var user = User.Create("Sara", "sara@dawiny.com", null, "hash");
        userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var sut = new ProfileService(userRepo, refreshRepo, storage, hasher, uow);

        var result = await sut.DeleteProfileAsync(user.Id);

        result.IsSuccess.Should().BeTrue();
        user.IsDeleted.Should().BeTrue();
        user.IsActive.Should().BeFalse();
        await refreshRepo.Received(1).RevokeAllForUserAsync(user.Id, Arg.Any<CancellationToken>());
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAddressAsync_WhenFirstAddress_ShouldAutomaticallyBeDefault()
    {
        var addrRepo = Substitute.For<IAddressRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var userId = Guid.NewGuid();
        addrRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(Array.Empty<UserAddress>());

        var sut = new AddressService(addrRepo, uow);

        var result = await sut.CreateAsync(
            userId,
            new CreateAddressRequest("123 St", 31.2, 29.9, "B1", "1", "2", "Main", null, IsDefault: false));

        result.IsSuccess.Should().BeTrue();
        result.Value.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteAddressAsync_WhenDeletingDefault_ShouldPromoteNextAddress()
    {
        var addrRepo = Substitute.For<IAddressRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var userId = Guid.NewGuid();

        var first = UserAddress.Create(userId, "Addr 1", 31.2, 29.9, "B1", "1", "1", "S1", null, true);
        var second = UserAddress.Create(userId, "Addr 2", 31.3, 29.8, "B2", "2", "2", "S2", null, false);

        addrRepo.GetByIdAsync(first.Id, userId, Arg.Any<CancellationToken>()).Returns(first);
        addrRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(new[] { first, second });

        var sut = new AddressService(addrRepo, uow);

        var result = await sut.DeleteAsync(userId, first.Id);

        result.IsSuccess.Should().BeTrue();
        addrRepo.Received(1).Remove(first);
        second.IsDefault.Should().BeTrue();
    }
}
