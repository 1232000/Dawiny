using FluentAssertions;
using Identity.Application.Abstractions;
using Identity.Application.Features.Auth.DTOs;
using Identity.Application.Features.Auth.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using NSubstitute;
using Xunit;

namespace Identity.UnitTests.Application;

public sealed class AuthServiceTests
{
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshRepo = Substitute.For<IRefreshTokenRepository>();
    private readonly IOtpRepository _otpRepo = Substitute.For<IOtpRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IJwtProvider _jwtProvider = Substitute.For<IJwtProvider>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IOtpService _otpService = Substitute.For<IOtpService>();
    private readonly IGoogleAuthService _googleAuth = Substitute.For<IGoogleAuthService>();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _jwtProvider.GenerateAccessToken(Arg.Any<User>()).Returns(("access-token", DateTime.UtcNow.AddMinutes(30)));
        _jwtProvider.GenerateRefreshToken().Returns(("refresh-token", DateTime.UtcNow.AddDays(14)));
        _sut = new AuthService(
            _userRepo,
            _refreshRepo,
            _otpRepo,
            _unitOfWork,
            _jwtProvider,
            _passwordHasher,
            _otpService,
            _googleAuth);
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailAlreadyExists_ShouldReturnConflict()
    {
        _userRepo.ExistsByEmailAsync("sara@dawiny.com", Arg.Any<CancellationToken>()).Returns(true);

        var result = await _sut.RegisterAsync(new RegisterRequest("Sara", "sara@dawiny.com", null, "Password@123", "Password@123"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.EmailExists");
        result.Error.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task RegisterAsync_WhenValid_ShouldCreateUserAndIssueTokens()
    {
        _userRepo.ExistsByEmailAsync("sara@dawiny.com", Arg.Any<CancellationToken>()).Returns(false);
        _passwordHasher.Hash("Password@123").Returns("hashed-pw");

        var result = await _sut.RegisterAsync(new RegisterRequest("Sara", "sara@dawiny.com", null, "Password@123", "Password@123"));

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("access-token");
        result.Value.RefreshToken.Should().Be("refresh-token");
        await _userRepo.Received(1).AddAsync(Arg.Is<User>(u => u.Email == "sara@dawiny.com"), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordInvalid_ShouldReturnUnauthorized()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "hashed-pw");
        _userRepo.GetByEmailOrPhoneAsync("sara@dawiny.com", Arg.Any<CancellationToken>()).Returns(user);
        _passwordHasher.Verify("wrong", "hashed-pw").Returns(false);

        var result = await _sut.LoginAsync(new LoginRequest("sara@dawiny.com", "wrong"));

        result.IsFailure.Should().BeTrue();
        result.Error.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task VerifyOtpAsync_WhenMaxAttemptsReached_ShouldReturnForbidden()
    {
        var otp = OtpVerification.Create(Guid.NewGuid(), "sara@dawiny.com", "HASH", OtpPurpose.ResetPassword, DateTime.UtcNow.AddMinutes(5));
        for (var i = 0; i < 5; i++) otp.IncrementAttempts();

        _otpRepo.GetLatestActiveAsync("sara@dawiny.com", OtpPurpose.ResetPassword, Arg.Any<CancellationToken>()).Returns(otp);

        var result = await _sut.VerifyOtpAsync(new VerifyOtpRequest("sara@dawiny.com", "123456"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.OtpLocked");
        result.Error.StatusCode.Should().Be(403);
    }

    [Fact]
    public async Task ResetPasswordAsync_WhenValid_ShouldUpdatePasswordAndRevokeTokens()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "old-hash");
        var otp = OtpVerification.Create(user.Id, user.Email, "CODEHASH", OtpPurpose.ResetPassword, DateTime.UtcNow.AddMinutes(5));
        otp.MarkVerified("RESETHASH");

        _otpService.Hash("raw-reset-token").Returns("RESETHASH");
        _otpRepo.GetByResetTokenHashAsync("RESETHASH", Arg.Any<CancellationToken>()).Returns(otp);
        _userRepo.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _passwordHasher.Hash("NewPass@123").Returns("new-hash");

        var result = await _sut.ResetPasswordAsync(new ResetPasswordRequest("raw-reset-token", "NewPass@123", "NewPass@123"));

        result.IsSuccess.Should().BeTrue();
        user.PasswordHash.Should().Be("new-hash");
        otp.IsUsed.Should().BeTrue();
        await _refreshRepo.Received(1).RevokeAllForUserAsync(user.Id, Arg.Any<CancellationToken>());
    }
}
