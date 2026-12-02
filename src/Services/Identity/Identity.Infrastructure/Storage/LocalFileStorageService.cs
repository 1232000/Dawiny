using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Storage;

public sealed class LocalFileStorageService : IFileStorageService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private static string AvatarsRoot => Path.GetFullPath(
        Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "avatars"));

    public async Task<string> SaveAvatarAsync(Guid userId, Stream content, string fileName, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            ext = ".jpg";

        var directory = Path.Combine(AvatarsRoot, userId.ToString());
        Directory.CreateDirectory(directory);

        var safeFileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(directory, safeFileName);

        await using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(fs, ct);

        return $"/avatars/{userId}/{safeFileName}";
    }

    public Task DeleteAvatarAsync(string? avatarUrl, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl) || !avatarUrl.StartsWith("/avatars/", StringComparison.OrdinalIgnoreCase))
            return Task.CompletedTask;

        var relativePath = avatarUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", relativePath));

        if (fullPath.StartsWith(AvatarsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}
