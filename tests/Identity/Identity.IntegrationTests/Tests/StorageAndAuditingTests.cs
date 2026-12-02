using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dawiny.BuildingBlocks.Pagination;
using FluentAssertions;
using Identity.Application.Features.Addresses.DTOs;
using Identity.Application.Features.Auth.DTOs;
using Identity.Application.Features.Profile.DTOs;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Storage;
using Identity.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.IntegrationTests.Tests;

public sealed class StorageAndAuditingTests : IClassFixture<IdentityApiFactory>
{
    private readonly IdentityApiFactory _factory;
    private readonly HttpClient _client;

    public StorageAndAuditingTests(IdentityApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<AuthResponse> RegisterUserAsync()
    {
        var email = $"audit_{Guid.NewGuid():N}@dawiny.com";
        var res = await _client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Audit User", email, null, "Password@123", "Password@123"));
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
    public async Task LocalFileStorageService_SaveAndDeleteAvatar_ShouldManageDiskFileSafely()
    {
        var storage = new LocalFileStorageService();
        var userId = Guid.NewGuid();
        using var stream = new MemoryStream([1, 2, 3, 4]);

        var avatarUrl = await storage.SaveAvatarAsync(userId, stream, "photo.png");
        avatarUrl.Should().StartWith($"/avatars/{userId}/");

        var expectedPath = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            avatarUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

        File.Exists(expectedPath).Should().BeTrue();

        await storage.DeleteAvatarAsync(avatarUrl);
        File.Exists(expectedPath).Should().BeFalse();

        // Path traversal attempt should safely no-op without throwing
        await storage.DeleteAvatarAsync("/avatars/../../appsettings.json");
    }

    [Fact]
    public async Task AuditLogs_ShouldRecordSoftDeletedAddress_ExcludeTokenSecrets_AndIsolateUsers()
    {
        var userA = await RegisterUserAsync();
        var userB = await RegisterUserAsync();

        // User A creates and deletes an address -> triggers Created and SoftDeleted audit logs
        var createAddr = await SendAuthedAsync(HttpMethod.Post, "/api/v1/addresses", userA.AccessToken,
            new CreateAddressRequest("Audit Addr", 31.2, 29.9, "B1", "1", "2", "Street", null, true));
        createAddr.StatusCode.Should().Be(HttpStatusCode.Created);
        var addr = (await createAddr.Content.ReadFromJsonAsync<AddressDto>())!;

        var deleteAddr = await SendAuthedAsync(HttpMethod.Delete, $"/api/v1/addresses/{addr.Id}", userA.AccessToken);
        deleteAddr.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // User A requests OTP -> creates OtpVerification audit log without CodeHash
        await _client.PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(userA.User.Email));

        var logsARes = await SendAuthedAsync(HttpMethod.Get, "/api/v1/profile/audit-logs?pageNumber=1&pageSize=50", userA.AccessToken);
        logsARes.StatusCode.Should().Be(HttpStatusCode.OK);
        var logsA = (await logsARes.Content.ReadFromJsonAsync<PagedList<AuditLogDto>>())!;

        logsA.Items.Should().Contain(l => l.EntityName == "User" && l.Action == "Created");
        logsA.Items.Should().Contain(l => l.EntityName == "UserAddress" && l.Action == "Created");
        logsA.Items.Should().Contain(l => l.EntityName == "UserAddress" && l.Action == "SoftDeleted");

        // Verify in DB directly that RefreshToken & OtpVerification audit logs exist without exposing secret columns
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var allLogs = await db.AuditLogs.ToListAsync();

            allLogs.Should().Contain(l => l.EntityName == "RefreshToken" && l.Action == "Created");
            allLogs.Should().Contain(l => l.EntityName == "OtpVerification" && l.Action == "Created");
            allLogs.Should().OnlyContain(l =>
                (l.NewValues == null || (!l.NewValues.Contains("PasswordHash") && !l.NewValues.Contains("\"Token\"") && !l.NewValues.Contains("CodeHash") && !l.NewValues.Contains("ResetTokenHash"))) &&
                (l.OldValues == null || (!l.OldValues.Contains("PasswordHash") && !l.OldValues.Contains("\"Token\"") && !l.OldValues.Contains("CodeHash") && !l.OldValues.Contains("ResetTokenHash"))));
        }

        // User B must not see User A's address audit logs
        var logsBRes = await SendAuthedAsync(HttpMethod.Get, "/api/v1/profile/audit-logs?pageNumber=1&pageSize=50", userB.AccessToken);
        logsBRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var logsB = (await logsBRes.Content.ReadFromJsonAsync<PagedList<AuditLogDto>>())!;

        logsB.Items.Should().NotContain(l => l.EntityId == addr.Id.ToString());
        logsB.Items.Should().NotContain(l => l.EntityId == userA.User.Id.ToString());
    }
}
