using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dawiny.BuildingBlocks.Pagination;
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

    private async Task<AuthResponse> RegisterUserAsync(string? phone = null, string password = "Password@123")
    {
        var email = $"user_{Guid.NewGuid():N}@dawiny.com";
        var res = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Sara Ahmed", email, phone, password, password));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await res.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private Task<HttpResponseMessage> SendAuthedAsync(HttpMethod method, string url, string token, object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            req.Content = JsonContent.Create(body);
        return _client.SendAsync(req);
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
    public async Task Register_LoginByEmailAndPhone_And_GetProfile_ShouldSucceed()
    {
        var phone = $"+2010{Random.Shared.Next(10000000, 99999999)}";
        var auth = await RegisterUserAsync(phone: phone);

        var emailLogin = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(auth.User.Email, "Password@123"));
        emailLogin.StatusCode.Should().Be(HttpStatusCode.OK);

        var phoneLogin = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(phone, "Password@123"));
        phoneLogin.StatusCode.Should().Be(HttpStatusCode.OK);

        var profileRes = await SendAuthedAsync(HttpMethod.Get, "/api/v1/profile", auth.AccessToken);
        profileRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = await profileRes.Content.ReadFromJsonAsync<ProfileDto>();
        profile!.Email.Should().Be(auth.User.Email);
        profile.PhoneNumber.Should().Be(phone);
    }

    [Fact]
    public async Task GoogleLogin_ValidAndInvalidTokens_ShouldReturnExpectedResults()
    {
        var invalidRes = await _client.PostAsJsonAsync("/api/v1/auth/google",
            new GoogleLoginRequest("invalid-token"));
        invalidRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var validRes = await _client.PostAsJsonAsync("/api/v1/auth/google",
            new GoogleLoginRequest("valid-google-token"));
        validRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await validRes.Content.ReadFromJsonAsync<AuthResponse>())!;
        auth.User.Email.Should().Be("google.user@dawiny.com");
    }

    [Fact]
    public async Task ForgotPassword_ResendOtp_VerifyOtp_ResetPassword_ShouldSucceed()
    {
        var auth = await RegisterUserAsync();

        var forgotRes = await _client.PostAsJsonAsync("/api/v1/auth/forgot-password",
            new ForgotPasswordRequest(auth.User.Email));
        forgotRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var firstCode = _factory.FakeOtp.SentCodes[auth.User.Email];

        var resendRes = await _client.PostAsJsonAsync("/api/v1/auth/resend-otp",
            new ResendOtpRequest(auth.User.Email));
        resendRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var latestCode = _factory.FakeOtp.SentCodes[auth.User.Email];
        latestCode.Should().NotBe(firstCode);

        var verifyRes = await _client.PostAsJsonAsync("/api/v1/auth/verify-otp",
            new VerifyOtpRequest(auth.User.Email, latestCode));
        verifyRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyBody = (await verifyRes.Content.ReadFromJsonAsync<VerifyOtpResponse>())!;

        var resetRes = await _client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new ResetPasswordRequest(verifyBody.ResetToken, "NewPass@123", "NewPass@123"));
        resetRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var loginNew = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(auth.User.Email, "NewPass@123"));
        loginNew.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UpdateProfile_ChangePassword_And_UploadAvatar_ShouldSucceed()
    {
        var auth = await RegisterUserAsync();
        var newPhone = $"+2012{Random.Shared.Next(10000000, 99999999)}";

        var updateRes = await SendAuthedAsync(
            HttpMethod.Put,
            "/api/v1/profile",
            auth.AccessToken,
            new UpdateProfileRequest("Sara Updated", newPhone));
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await updateRes.Content.ReadFromJsonAsync<ProfileDto>())!;
        updated.FullName.Should().Be("Sara Updated");
        updated.PhoneNumber.Should().Be(newPhone);

        var changePwRes = await SendAuthedAsync(
            HttpMethod.Put,
            "/api/v1/profile/change-password",
            auth.AccessToken,
            new ChangePasswordRequest("Password@123", "UpdatedPass@123", "UpdatedPass@123"));
        changePwRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var loginUpdated = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(auth.User.Email, "UpdatedPass@123"));
        loginUpdated.StatusCode.Should().Be(HttpStatusCode.OK);

        // Empty file returns 400
        using (var emptyForm = new MultipartFormDataContent())
        {
            var emptyContent = new ByteArrayContent([]);
            emptyForm.Add(emptyContent, "file", "empty.png");
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/profile/avatar");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
            req.Content = emptyForm;
            var emptyRes = await _client.SendAsync(req);
            emptyRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        // Valid avatar file returns URL
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent([137, 80, 78, 71, 13, 10, 26, 10]);
        form.Add(fileContent, "file", "avatar.png");
        using var avatarReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/profile/avatar");
        avatarReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        avatarReq.Content = form;
        var avatarRes = await _client.SendAsync(avatarReq);
        avatarRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var avatar = (await avatarRes.Content.ReadFromJsonAsync<AvatarResponse>())!;
        avatar.AvatarUrl.Should().StartWith($"/avatars/{auth.User.Id}/");

        // Delete avatar clears AvatarUrl
        var deleteAvatarRes = await SendAuthedAsync(HttpMethod.Delete, "/api/v1/profile/avatar", auth.AccessToken);
        deleteAvatarRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var profileAfterDelete = await SendAuthedAsync(HttpMethod.Get, "/api/v1/profile", auth.AccessToken);
        (await profileAfterDelete.Content.ReadFromJsonAsync<ProfileDto>())!.AvatarUrl.Should().BeNull();
    }

    [Fact]
    public async Task AuditLogs_ShouldRecordEntityChanges_AndExcludeSensitiveProperties()
    {
        var auth = await RegisterUserAsync();

        var updateRes = await SendAuthedAsync(
            HttpMethod.Put,
            "/api/v1/profile",
            auth.AccessToken,
            new UpdateProfileRequest("Sara Audited", null));
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var logsRes = await SendAuthedAsync(HttpMethod.Get, "/api/v1/profile/audit-logs?pageNumber=1&pageSize=20", auth.AccessToken);
        logsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var page = (await logsRes.Content.ReadFromJsonAsync<PagedList<AuditLogDto>>())!;
        page.Items.Should().Contain(l => l.EntityName == "User" && l.Action == "Created");
        page.Items.Should().Contain(l => l.EntityName == "User" && l.Action == "Updated" && l.NewValues!.Contains("Sara Audited"));
        page.Items.Should().OnlyContain(l =>
            (l.NewValues == null || !l.NewValues.Contains("PasswordHash")) &&
            (l.OldValues == null || !l.OldValues.Contains("PasswordHash")));
    }

    [Fact]
    public async Task Addresses_FullCrud_DefaultSwitching_And_SoftDelete_ShouldSucceed()
    {
        var auth = await RegisterUserAsync();

        var create1Res = await SendAuthedAsync(HttpMethod.Post, "/api/v1/addresses", auth.AccessToken,
            new CreateAddressRequest("Addr 1", 31.2, 29.9, "B1", "1", "10", "Street 1", null, true));
        create1Res.StatusCode.Should().Be(HttpStatusCode.Created);
        var addr1 = (await create1Res.Content.ReadFromJsonAsync<AddressDto>())!;

        var create2Res = await SendAuthedAsync(HttpMethod.Post, "/api/v1/addresses", auth.AccessToken,
            new CreateAddressRequest("Addr 2", 31.3, 29.8, "B2", "2", "20", "Street 2", "Gate 2", false));
        create2Res.StatusCode.Should().Be(HttpStatusCode.Created);
        var addr2 = (await create2Res.Content.ReadFromJsonAsync<AddressDto>())!;

        var defaultRes = await SendAuthedAsync(HttpMethod.Get, "/api/v1/addresses/default", auth.AccessToken);
        defaultRes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await defaultRes.Content.ReadFromJsonAsync<AddressDto>())!.Id.Should().Be(addr1.Id);

        var getByIdRes = await SendAuthedAsync(HttpMethod.Get, $"/api/v1/addresses/{addr2.Id}", auth.AccessToken);
        getByIdRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var updateRes = await SendAuthedAsync(HttpMethod.Put, $"/api/v1/addresses/{addr2.Id}", auth.AccessToken,
            new UpdateAddressRequest("Addr 2 Updated", 31.4, 29.7, "B2-New", "3", "30", "Street 2", "Updated"));
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await updateRes.Content.ReadFromJsonAsync<AddressDto>())!.FormattedAddress.Should().Be("Addr 2 Updated");

        var setDefaultRes = await SendAuthedAsync(HttpMethod.Patch, $"/api/v1/addresses/{addr2.Id}/default", auth.AccessToken);
        setDefaultRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var newDefaultRes = await SendAuthedAsync(HttpMethod.Get, "/api/v1/addresses/default", auth.AccessToken);
        (await newDefaultRes.Content.ReadFromJsonAsync<AddressDto>())!.Id.Should().Be(addr2.Id);

        var deleteRes = await SendAuthedAsync(HttpMethod.Delete, $"/api/v1/addresses/{addr2.Id}", auth.AccessToken);
        deleteRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var deletedLookup = await SendAuthedAsync(HttpMethod.Get, $"/api/v1/addresses/{addr2.Id}", auth.AccessToken);
        deletedLookup.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var promotedDefault = await SendAuthedAsync(HttpMethod.Get, "/api/v1/addresses/default", auth.AccessToken);
        (await promotedDefault.Content.ReadFromJsonAsync<AddressDto>())!.Id.Should().Be(addr1.Id);
    }

    [Fact]
    public async Task DeleteAccount_Then_ReRegisterSameEmail_ShouldCreateIndependentNewAccount()
    {
        var phone = $"+2015{Random.Shared.Next(10000000, 99999999)}";
        var auth1 = await RegisterUserAsync(phone: phone);

        var addrRes = await SendAuthedAsync(HttpMethod.Post, "/api/v1/addresses", auth1.AccessToken,
            new CreateAddressRequest("123 Alexandria", 31.2, 29.9, "B1", "1", "2", "Teseen", null, true));
        addrRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var delRes = await SendAuthedAsync(HttpMethod.Delete, "/api/v1/profile", auth1.AccessToken);
        delRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var loginOld = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(auth1.User.Email, "Password@123"));
        loginOld.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var reg2 = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Fresh Account", auth1.User.Email, phone, "Password@123", "Password@123"));
        reg2.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth2 = (await reg2.Content.ReadFromJsonAsync<AuthResponse>())!;

        auth2.User.Id.Should().NotBe(auth1.User.Id);

        var listRes = await SendAuthedAsync(HttpMethod.Get, "/api/v1/addresses", auth2.AccessToken);
        listRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var addresses = await listRes.Content.ReadFromJsonAsync<List<AddressDto>>();
        addresses.Should().BeEmpty();
    }

    [Fact]
    public async Task RefreshToken_And_Logout_ShouldRotateAndRevokeTokens()
    {
        var auth1 = await RegisterUserAsync();

        var refreshRes = await _client.PostAsJsonAsync("/api/v1/auth/refresh-token",
            new RefreshTokenRequest(auth1.RefreshToken));
        refreshRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth2 = (await refreshRes.Content.ReadFromJsonAsync<AuthResponse>())!;
        auth2.RefreshToken.Should().NotBe(auth1.RefreshToken);

        var replayOld = await _client.PostAsJsonAsync("/api/v1/auth/refresh-token",
            new RefreshTokenRequest(auth1.RefreshToken));
        replayOld.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var logoutRes = await SendAuthedAsync(HttpMethod.Post, "/api/v1/auth/logout",
            auth2.AccessToken, new LogoutRequest(auth2.RefreshToken));
        logoutRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterLogout = await _client.PostAsJsonAsync("/api/v1/auth/refresh-token",
            new RefreshTokenRequest(auth2.RefreshToken));
        afterLogout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
