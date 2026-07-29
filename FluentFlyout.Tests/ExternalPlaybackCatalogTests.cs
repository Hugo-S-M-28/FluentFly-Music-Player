using System.Runtime.InteropServices;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Services;
using Xunit;

namespace FluentFlyout.Tests;

public class ExternalPlaybackCatalogTests
{
    [Theory]
    [InlineData(unchecked((int)0x80070015))]
    [InlineData(unchecked((int)0x80070490))]
    [InlineData(unchecked((int)0x800706BA))]
    [InlineData(unchecked((int)0x800706BE))]
    [InlineData(unchecked((int)0x80010108))]
    [InlineData(unchecked((int)0x8001010E))]
    public void IsTransientMediaSessionException_RecognizesUnavailableSessions(int hresult)
    {
        var exception = new COMException("test", hresult);

        Assert.True(ExternalPlaybackCatalog.IsTransientMediaSessionException(exception));
    }

    [Fact]
    public void IsTransientMediaSessionException_RejectsUnrelatedComErrors()
    {
        var exception = new COMException("test", unchecked((int)0x80004005));

        Assert.False(ExternalPlaybackCatalog.IsTransientMediaSessionException(exception));
    }

    [Theory]
    [InlineData(
        "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic",
        "Microsoft.ZuneMusic_8wekyb3d8bbwe")]
    [InlineData(
        "Microsoft.ScreenSketch_8wekyb3d8bbwe",
        "Microsoft.ScreenSketch_8wekyb3d8bbwe")]
    [InlineData("Spotify.exe", null)]
    [InlineData("", null)]
    public void GetPackageFamilyName_ExtractsPackagedApplicationId(
        string sessionId,
        string? expected)
    {
        Assert.Equal(expected, PackageDisplayNameResolver.GetPackageFamilyName(sessionId));
    }

    [Theory]
    [InlineData("Spotify.exe", "Spotify")]
    [InlineData("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "Spotify")]
    [InlineData("SpotifyAB.SpotifyMusic_zpdnekdrzrea0", "Spotify")]
    [InlineData("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", "Windows Media Player")]
    [InlineData("Microsoft.ZuneMusic_8wekyb3d8bbwe", "Windows Media Player")]
    [InlineData("Microsoft.ZuneVideo_8wekyb3d8bbwe!Microsoft.ZuneVideo", "Movies & TV")]
    [InlineData("Microsoft.ScreenSketch_8wekyb3d8bbwe!App", "Snipping Tool")]
    [InlineData("MSEdge", "Microsoft Edge")]
    [InlineData("msedge.exe", "Microsoft Edge")]
    [InlineData("Fluent.Package_123!App", "Fluent.Package_123")]
    [InlineData(@"C:\Apps\vlc.exe", "vlc")]
    public void GetApplicationName_NormalizesSessionId(string sessionId, string expected)
    {
        Assert.Equal(expected, ExternalPlaybackCatalog.GetApplicationName(sessionId));
    }

    [Theory]
    [InlineData(
        "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify",
        true,
        true,
        false)]
    [InlineData(
        "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic",
        true,
        true,
        true)]
    [InlineData(
        "Microsoft.ScreenSketch_8wekyb3d8bbwe!App",
        true,
        true,
        true)]
    [InlineData(
        "ThirdParty.Player_abc123!App",
        false,
        true,
        true)]
    [InlineData(
        "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic",
        true,
        false,
        false)]
    public void ShouldPreferPackageIcon_PreservesValidThirdPartyProcessIcons(
        string sessionId,
        bool hasProcessIcon,
        bool hasPackageIcon,
        bool expected)
    {
        Assert.Equal(
            expected,
            ExternalPlaybackCatalog.ShouldPreferPackageIcon(
                sessionId,
                hasProcessIcon,
                hasPackageIcon));
    }
}
