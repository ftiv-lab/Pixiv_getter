using System;
using System.IO;

namespace PixivGetterGui.Services;

public static class DownloadDirectoryResolver
{
    private const string DefaultDownloadDir = "downloads";

    public static string Normalize(string? configuredDownloadDir)
    {
        var trimmed = configuredDownloadDir?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? DefaultDownloadDir : trimmed;
    }

    public static string ResolveFullPath(string repoRoot, string? configuredDownloadDir)
    {
        if (string.IsNullOrWhiteSpace(repoRoot))
        {
            throw new ArgumentException("Repository root is required.", nameof(repoRoot));
        }

        var normalized = Normalize(configuredDownloadDir);
        return Path.GetFullPath(Path.Combine(repoRoot, normalized));
    }
}
