using PixivGetterGui.ViewModels;
using Xunit;

namespace PixivGetterGui.Tests;

public class TryParsePixivUrlTests
{
    [Theory]
    [InlineData("https://www.pixiv.net/artworks/12345", "illust", "12345")]
    [InlineData("https://www.pixiv.net/en/artworks/98765", "illust", "98765")]
    [InlineData("https://pixiv.net/artworks/11111", "illust", "11111")]
    public void ParsePixivUrl_ArtworkUrl_ReturnsIllustMode(string url, string expectedMode, string expectedId)
    {
        var result = MainViewModel.ParsePixivUrl(url);

        Assert.NotNull(result);
        Assert.Equal(expectedMode, result.Value.Mode);
        Assert.Equal(expectedId, result.Value.Id);
    }

    [Theory]
    [InlineData("https://www.pixiv.net/users/67890", "user", "67890")]
    [InlineData("https://www.pixiv.net/en/users/67890", "user", "67890")]
    [InlineData("https://www.pixiv.net/users/67890/illustrations", "user", "67890")]
    public void ParsePixivUrl_UserUrl_ReturnsUserMode(string url, string expectedMode, string expectedId)
    {
        var result = MainViewModel.ParsePixivUrl(url);

        Assert.NotNull(result);
        Assert.Equal(expectedMode, result.Value.Mode);
        Assert.Equal(expectedId, result.Value.Id);
    }

    [Theory]
    [InlineData("https://www.pixiv.net/users/67890/bookmarks/artworks", "bookmarks", "67890")]
    [InlineData("https://www.pixiv.net/en/users/67890/bookmarks", "bookmarks", "67890")]
    public void ParsePixivUrl_BookmarkUrl_ReturnsBookmarksMode(string url, string expectedMode, string expectedId)
    {
        var result = MainViewModel.ParsePixivUrl(url);

        Assert.NotNull(result);
        Assert.Equal(expectedMode, result.Value.Mode);
        Assert.Equal(expectedId, result.Value.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://www.google.com")]
    [InlineData("not a url")]
    [InlineData("https://www.pixiv.net/")]
    public void ParsePixivUrl_InvalidInput_ReturnsNull(string? url)
    {
        var result = MainViewModel.ParsePixivUrl(url!);
        Assert.Null(result);
    }

    [Fact]
    public void ParsePixivUrl_UrlWithExtraPath_StillExtractsId()
    {
        var result = MainViewModel.ParsePixivUrl("https://www.pixiv.net/artworks/12345?ref=top");
        Assert.NotNull(result);
        Assert.Equal("illust", result.Value.Mode);
        Assert.Equal("12345", result.Value.Id);
    }

    [Fact]
    public void ParsePixivUrl_UrlWithTrailingText_StillExtractsId()
    {
        var result = MainViewModel.ParsePixivUrl("Check out https://www.pixiv.net/artworks/99999 !");
        Assert.Null(result);
    }

    [Theory]
    [InlineData("https://example.com/redirect?to=https://www.pixiv.net/artworks/12345")]
    [InlineData("https://evil-pixiv.net/artworks/12345")]
    [InlineData("ftp://www.pixiv.net/artworks/12345")]
    public void ParsePixivUrl_InvalidHostOrScheme_ReturnsNull(string url)
    {
        var result = MainViewModel.ParsePixivUrl(url);
        Assert.Null(result);
    }
}
