using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Identity.IntegrationTests.Infrastructure;

public sealed class FakeOtpService : IOtpService
{
    public ConcurrentDictionary<string, string> SentCodes { get; } = new(StringComparer.OrdinalIgnoreCase);
    private int _counter = 100000;

    public string GenerateCode() => Interlocked.Increment(ref _counter).ToString();

    public string GenerateResetToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public string Hash(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public Task SendOtpAsync(string target, string code, CancellationToken ct = default)
    {
        SentCodes[target] = code;
        return Task.CompletedTask;
    }
}

public sealed class FakeGoogleAuthService : IGoogleAuthService
{
    public Task<GoogleUserInfo?> ValidateIdTokenAsync(string idToken, CancellationToken ct = default)
    {
        if (idToken == "valid-google-token")
        {
            return Task.FromResult<GoogleUserInfo?>(new GoogleUserInfo(
                "google-sub-123",
                "google.user@dawiny.com",
                "Google Sara",
                "https://example.com/avatar.png"));
        }

        return Task.FromResult<GoogleUserInfo?>(null);
    }
}

public sealed class IdentityApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    public FakeOtpService FakeOtp { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<IdentityDbContext>>();
            services.RemoveAll<IdentityDbContext>();

            services.AddDbContext<IdentityDbContext>(options =>
                options.UseSqlite(_connection));

            services.RemoveAll<IOtpService>();
            services.AddSingleton<IOtpService>(FakeOtp);

            services.RemoveAll<IGoogleAuthService>();
            services.AddSingleton<IGoogleAuthService, FakeGoogleAuthService>();
        });
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    public new async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
        await base.DisposeAsync();
    }
}
