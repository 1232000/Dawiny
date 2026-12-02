using FluentAssertions;
using Identity.Application.Features.Auth.DTOs;
using Identity.Application.Features.Auth.Validators;
using Xunit;

namespace Identity.UnitTests.Application;

public sealed class AuthValidatorsTests
{
    private readonly RegisterRequestValidator _registerValidator = new();
    private readonly LoginRequestValidator _loginValidator = new();
    private readonly ResetPasswordRequestValidator _resetValidator = new();

    [Fact]
    public void Register_WithValidData_ShouldPass()
    {
        var request = new RegisterRequest("Sara Ahmed", "sara@dawiny.com", "+201012345678", "Password@123", "Password@123");

        var result = _registerValidator.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Register_WhenPasswordsMismatch_ShouldFail()
    {
        var request = new RegisterRequest("Sara Ahmed", "sara@dawiny.com", null, "Password@123", "Different@123");

        var result = _registerValidator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(RegisterRequest.ConfirmPassword));
    }

    [Fact]
    public void Register_WithInvalidPhone_ShouldFail()
    {
        var request = new RegisterRequest("Sara Ahmed", "sara@dawiny.com", "abc", "Password@123", "Password@123");

        var result = _registerValidator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(RegisterRequest.PhoneNumber));
    }

    [Fact]
    public void Login_WhenIdentifierEmpty_ShouldFail()
    {
        var result = _loginValidator.Validate(new LoginRequest("", "Password@123"));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void ResetPassword_WhenShortPassword_ShouldFail()
    {
        var result = _resetValidator.Validate(new ResetPasswordRequest("token", "123", "123"));

        result.IsValid.Should().BeFalse();
    }
}
