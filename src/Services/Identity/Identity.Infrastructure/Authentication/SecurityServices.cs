using System.Security.Cryptography;
using System.Text;
using Google.Apis.Auth;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Authentication;

public sealed class PasswordHasherService : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(string password)
        => _hasher.HashPassword(null!, password);

    public bool Verify(string password, string passwordHash)
        => _hasher.VerifyHashedPassword(null!, passwordHash, password) != PasswordVerificationResult.Failed;
}

public sealed class OtpService(ILogger<OtpService> logger) : IOtpService
{
    public string GenerateCode()
        => RandomNumberGenerator.GetInt32(100000, 999999).ToString();

    public string GenerateResetToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public string Hash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }

    public Task SendOtpAsync(string target, string code, CancellationToken ct = default)
    {
        // TODO: Integrate SMTP / SendGrid / SMS provider in production.
        logger.LogInformation("OTP generated for {Target}: {Code}", target, code);
        return Task.CompletedTask;
    }
}

public sealed class GoogleAuthService(IConfiguration configuration, ILogger<GoogleAuthService> logger) : IGoogleAuthService
{
    public async Task<GoogleUserInfo?> ValidateIdTokenAsync(string idToken, CancellationToken ct = default)
    {
        try
        {
            var clientId = configuration["GoogleAuth:ClientId"];
            var settings = string.IsNullOrWhiteSpace(clientId)
                ? new GoogleJsonWebSignature.ValidationSettings()
                : new GoogleJsonWebSignature.ValidationSettings { Audience = [clientId] };

            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);
            return new GoogleUserInfo(payload.Subject, payload.Email, payload.Name, payload.Picture);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Google ID token validation failed.");
            return null;
        }
    }
}
