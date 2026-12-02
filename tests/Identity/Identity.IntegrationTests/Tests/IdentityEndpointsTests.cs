using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Identity.Application.Features.Addresses.DTOs;
using Identity.Application.Features.Auth.DTOs;
using Identity.Application.Features.Profile.DTOs;
using Identity.IntegrationTests.Infrastructure;
using Xunit;

namespace Identity.IntegrationTests.Tests;

public sealed class IdentityEndpointsTests : IClassFixture<IdentityApiFactory>
{
    private readonly IdentityApiFactory _factory;
    private readonly HttpClient _client;

    public IdentityEndpointsTests(IdentityApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task HealthCheck_ShouldReturnHealthy()
    {
        var response = await _client.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Profile_WithoutToken_ShouldReturnUnauthorized()
    {
        var response = await _client.GetAsync("/api/v1/profile");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Register_Login_And_GetProfile_ShouldSucceed()
    {
        var email = $"user_{Guid.NewGuid():N}@dawiny.com";
        var registerRes = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Sara Ahmed", email, null, "Password@123", "Password@123"));

        registerRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        auth!.AccessToken.Should().NotBeNullOrWhiteSpace();

        var loginRes = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(email, "Password@123"));
        loginRes.StatusCode.Should().Be(HttpStatusCode.OK);

        using var profileReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/profile");
        profileReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var profileRes = await _client.SendAsync(profileReq);

        profileRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = await profileRes.Content.ReadFromJsonAsync<ProfileDto>();
        profile!.Email.Should().Be(email);
    }

    [Fact]
    public async Task DeleteAccount_Then_ReRegisterSameEmail_ShouldCreateIndependentNewAccount()
    {
        var email = $"rejoin_{Guid.NewGuid():N}@dawiny.com";

        // 1. Register first account
        var reg1 = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("First Account", email, "+201111111111", "Password@123", "Password@123"));
        reg1.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth1 = (await reg1.Content.ReadFromJsonAsync<AuthResponse>())!;

        // 2. Add an address to first account
        using (var addAddr = new HttpRequestMessage(HttpMethod.Post, "/api/v1/addresses"))
        {
            addAddr.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth1.AccessToken);
            addAddr.Content = JsonContent.Create(new CreateAddressRequest(
                "123 Alexandria", 31.2, 29.9, "B1", "1", "2", "Teseen", null, true));
            var addrRes = await _client.SendAsync(addAddr);
            addrRes.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        // 3. Soft-delete first account
        using (var delReq = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/profile"))
        {
            delReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth1.AccessToken);
            var delRes = await _client.SendAsync(delReq);
            delRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        // 4. Old credentials cannot log in and old token sees NotFound
        var loginOld = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(email, "Password@123"));
        loginOld.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 5. Re-register with the exact same email & phone
        var reg2 = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Fresh Account", email, "+201111111111", "Password@123", "Password@123"));
        reg2.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth2 = (await reg2.Content.ReadFromJsonAsync<AuthResponse>())!;

        auth2.User.Id.Should().NotBe(auth1.User.Id);

        // 6. New account has no addresses from deleted account
        using var getAddr = new HttpRequestMessage(HttpMethod.Get, "/api/v1/addresses");
        getAddr.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth2.AccessToken);
        var listRes = await _client.SendAsync(getAddr);
        listRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var addresses = await listRes.Content.ReadFromJsonAsync<List<AddressDto>>();
        addresses.Should().BeEmpty();
    }

    [Fact]
    public async Task ForgotPassword_VerifyOtp_ResetPassword_And_Login_ShouldSucceed()
    {
        var email = $"otp_{Guid.NewGuid():N}@dawiny.com";
        await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Otp User", email, null, "OldPass@123", "OldPass@123"));

        var forgotRes = await _client.PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(email));
        forgotRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var code = _factory.FakeOtp.SentCodes[email];
        var verifyRes = await _client.PostAsJsonAsync("/api/v1/auth/verify-otp", new VerifyOtpRequest(email, code));
        verifyRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyBody = (await verifyRes.Content.ReadFromJsonAsync<VerifyOtpResponse>())!;

        var resetRes = await _client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new ResetPasswordRequest(verifyBody.ResetToken, "NewPass@123", "NewPass@123"));
        resetRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var loginNew = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "NewPass@123"));
        loginNew.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RefreshToken_And_Logout_ShouldRotateAndRevokeTokens()
    {
        var email = $"rt_{Guid.NewGuid():N}@dawiny.com";
        var regRes = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("RT User", email, null, "Password@123", "Password@123"));
        var auth1 = (await regRes.Content.ReadFromJsonAsync<AuthResponse>())!;

        var refreshRes = await _client.PostAsJsonAsync("/api/v1/auth/refresh-token",
            new RefreshTokenRequest(auth1.RefreshToken));
        refreshRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth2 = (await refreshRes.Content.ReadFromJsonAsync<AuthResponse>())!;
        auth2.RefreshToken.Should().NotBe(auth1.RefreshToken);

        // Old rotated token is now invalid
        var replayOld = await _client.PostAsJsonAsync("/api/v1/auth/refresh-token",
            new RefreshTokenRequest(auth1.RefreshToken));
        replayOld.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Logout revokes active refresh token
        using var logoutReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logoutReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth2.AccessToken);
        logoutReq.Content = JsonContent.Create(new LogoutRequest(auth2.RefreshToken));
        var logoutRes = await _client.SendAsync(logoutReq);
        logoutRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterLogout = await _client.PostAsJsonAsync("/api/v1/auth/refresh-token",
            new RefreshTokenRequest(auth2.RefreshToken));
        afterLogout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
