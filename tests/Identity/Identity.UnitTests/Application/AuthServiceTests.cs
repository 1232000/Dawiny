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
    public async Task RegisterAsync_WhenPhoneAlreadyExists_ShouldReturnConflict()
    {
        _userRepo.ExistsByEmailAsync("sara@dawiny.com", Arg.Any<CancellationToken>()).Returns(false);
        _userRepo.ExistsByPhoneAsync("+201012345678", Arg.Any<CancellationToken>()).Returns(true);

        var result = await _sut.RegisterAsync(new RegisterRequest("Sara", "sara@dawiny.com", "+201012345678", "Password@123", "Password@123"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.PhoneExists");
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
    public async Task ForgotPasswordAsync_WhenUserDoesNotExist_ShouldStillSucceedWithoutSendingOtp()
    {
        _userRepo.GetByEmailAsync("unknown@dawiny.com", Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await _sut.ForgotPasswordAsync(new ForgotPasswordRequest("unknown@dawiny.com"));

        result.IsSuccess.Should().BeTrue();
        await _otpService.DidNotReceive().SendOtpAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResendOtpAsync_WhenUserActive_ShouldSaveAndSendNewOtp()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "hash");
        _userRepo.GetByEmailAsync("sara@dawiny.com", Arg.Any<CancellationToken>()).Returns(user);
        _otpService.GenerateCode().Returns("112233");
        _otpService.Hash("112233").Returns("CODEHASH");

        var result = await _sut.ResendOtpAsync(new ResendOtpRequest("sara@dawiny.com"));

        result.IsSuccess.Should().BeTrue();
        await _otpRepo.Received(1).AddAsync(Arg.Is<OtpVerification>(o => o.CodeHash == "CODEHASH"), Arg.Any<CancellationToken>());
        await _otpService.Received(1).SendOtpAsync("sara@dawiny.com", "112233", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyOtpAsync_WhenExpired_ShouldReturnValidationError()
    {
        var otp = OtpVerification.Create(Guid.NewGuid(), "sara@dawiny.com", "HASH", OtpPurpose.ResetPassword, DateTime.UtcNow.AddMinutes(-1));
        _otpRepo.GetLatestActiveAsync("sara@dawiny.com", OtpPurpose.ResetPassword, Arg.Any<CancellationToken>()).Returns(otp);

        var result = await _sut.VerifyOtpAsync(new VerifyOtpRequest("sara@dawiny.com", "123456"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.OtpInvalid");
    }

    [Fact]
    public async Task VerifyOtpAsync_WhenWrongCode_ShouldIncrementAttempts()
    {
        var otp = OtpVerification.Create(Guid.NewGuid(), "sara@dawiny.com", "CORRECT_HASH", OtpPurpose.ResetPassword, DateTime.UtcNow.AddMinutes(5));
        _otpRepo.GetLatestActiveAsync("sara@dawiny.com", OtpPurpose.ResetPassword, Arg.Any<CancellationToken>()).Returns(otp);
        _otpService.Hash("000000").Returns("WRONG_HASH");

        var result = await _sut.VerifyOtpAsync(new VerifyOtpRequest("sara@dawiny.com", "000000"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.OtpIncorrect");
        otp.AttemptsCount.Should().Be(1);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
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

    [Fact]
    public async Task GoogleLoginAsync_WhenTokenInvalid_ShouldReturnUnauthorized()
    {
        _googleAuth.ValidateIdTokenAsync("bad-token", Arg.Any<CancellationToken>()).Returns((GoogleUserInfo?)null);

        var result = await _sut.GoogleLoginAsync(new GoogleLoginRequest("bad-token"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.GoogleFailed");
        result.Error.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task GoogleLoginAsync_WhenNewUser_ShouldCreateUserAndIssueTokens()
    {
        var googleInfo = new GoogleUserInfo("g-123", "guser@dawiny.com", "Google User", "https://img/a.png");
        _googleAuth.ValidateIdTokenAsync("valid-token", Arg.Any<CancellationToken>()).Returns(googleInfo);

        var result = await _sut.GoogleLoginAsync(new GoogleLoginRequest("valid-token"));

        result.IsSuccess.Should().BeTrue();
        await _userRepo.Received(1).AddAsync(Arg.Is<User>(u => u.GoogleId == "g-123" && u.Email == "guser@dawiny.com"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GoogleLoginAsync_WhenExistingUserWithoutGoogleId_ShouldLinkAccount()
    {
        var user = User.Create("Sara", "sara@dawiny.com", null, "hash");
        var googleInfo = new GoogleUserInfo("g-456", "sara@dawiny.com", "Sara", null);

        _googleAuth.ValidateIdTokenAsync("valid-token", Arg.Any<CancellationToken>()).Returns(googleInfo);
        _userRepo.GetByGoogleIdAsync("g-456", Arg.Any<CancellationToken>()).Returns((User?)null);
        _userRepo.GetByEmailAsync("sara@dawiny.com", Arg.Any<CancellationToken>()).Returns(user);

        var result = await _sut.GoogleLoginAsync(new GoogleLoginRequest("valid-token"));

        result.IsSuccess.Should().BeTrue();
        user.GoogleId.Should().Be("g-456");
    }
}
