using System.IO;
using PixivGetterGui.Services;

namespace PixivGetterGui.Tests;

public class DownloadDirectoryResolverTests
{
    [Fact]
    public void Normalize_BlankValue_ReturnsDefault()
    {
        var actual = DownloadDirectoryResolver.Normalize("   ");
        Assert.Equal("downloads", actual);
    }

    [Fact]
    public void ResolveFullPath_RelativeValue_UsesRepositoryRoot()
    {
        var repoRoot = @"O:\repo\pixiv_getter";
        var expected = Path.GetFullPath(Path.Combine(repoRoot, "pixiv_downloads"));

        var actual = DownloadDirectoryResolver.ResolveFullPath(repoRoot, "pixiv_downloads");

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ResolveFullPath_AbsoluteValue_UsesAbsolutePath()
    {
        var repoRoot = @"O:\repo\pixiv_getter";
        var configured = @"O:\custom\pixiv_downloads";
        var expected = Path.GetFullPath(configured);

        var actual = DownloadDirectoryResolver.ResolveFullPath(repoRoot, configured);

        Assert.Equal(expected, actual);
    }
}
