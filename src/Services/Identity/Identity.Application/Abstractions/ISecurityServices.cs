using Identity.Domain.Entities;

namespace Identity.Application.Abstractions;

public interface IJwtProvider
{
    (string Token, DateTime ExpiresAt) GenerateAccessToken(User user);
    (string Token, DateTime ExpiresAt) GenerateRefreshToken();
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface IOtpService
{
    string GenerateCode();
    string GenerateResetToken();
    string Hash(string value);
    Task SendOtpAsync(string target, string code, CancellationToken ct = default);
}

public sealed record GoogleUserInfo(string GoogleId, string Email, string FullName, string? AvatarUrl);

public interface IGoogleAuthService
{
    Task<GoogleUserInfo?> ValidateIdTokenAsync(string idToken, CancellationToken ct = default);
}

public interface IFileStorageService
{
    Task<string> SaveAvatarAsync(Guid userId, Stream content, string fileName, CancellationToken ct = default);
    Task DeleteAvatarAsync(string? avatarUrl, CancellationToken ct = default);
}
