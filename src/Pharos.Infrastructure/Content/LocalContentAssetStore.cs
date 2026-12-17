using Microsoft.Extensions.Configuration;
using Pharos.Application.Content;

namespace Pharos.Infrastructure.Content;

public sealed class LocalContentAssetStore(IConfiguration configuration) : IContentAssetStore
{
    private string ResolveRoot()
    {
        var configured = configuration["Content:AssetRoot"];
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.GetFullPath(configured);

        return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", ".secrets", "content-assets"));
    }

    public async Task<string> SaveAsync(string workspaceSlug, Guid contentVersionId, string fileName, byte[] content, CancellationToken ct)
    {
        var safeSlug = SanitizeSegment(workspaceSlug);
        var ext = Path.GetExtension(fileName);
        var safeFile = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var relPath = Path.Combine(safeSlug, contentVersionId.ToString("N"), safeFile);
        var fullPath = Path.GetFullPath(Path.Combine(ResolveRoot(), relPath));

        var root = ResolveRoot();
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid asset path outside storage root.");

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, content, ct);
        return relPath.Replace('\\', '/');
    }

    public async Task<byte[]?> ReadAsync(string storagePath, CancellationToken ct)
    {
        var root = ResolveRoot();
        var fullPath = Path.GetFullPath(Path.Combine(root, storagePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
            return null;

        return await File.ReadAllBytesAsync(fullPath, ct);
    }

    public Task DeleteAsync(string storagePath, CancellationToken ct)
    {
        var root = ResolveRoot();
        var fullPath = Path.GetFullPath(Path.Combine(root, storagePath.Replace('/', Path.DirectorySeparatorChar)));
        if (fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
            File.Delete(fullPath);

        return Task.CompletedTask;
    }

    private static string SanitizeSegment(string s) =>
        new((s ?? "ws").Trim().ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
}
