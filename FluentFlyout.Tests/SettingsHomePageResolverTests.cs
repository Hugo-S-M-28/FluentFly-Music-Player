using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Views.Pages;
using FluentFlyoutWPF.Services;
using Xunit;

namespace FluentFlyout.Tests;

public class SettingsHomePageResolverTests
{
    [Theory]
    [InlineData(PlaybackSourceMode.InternalPlayer, typeof(HomePage))]
    [InlineData(PlaybackSourceMode.ExternalMediaControl, typeof(ExternalHomePage))]
    public void ResolveHomePage_ReturnsPageForActiveMode(PlaybackSourceMode mode, Type expected)
    {
        Assert.Equal(expected, SettingsHomePageResolver.ResolveHomePage(mode));
    }

    [Theory]
    [InlineData(typeof(HomePage), PlaybackSourceMode.InternalPlayer)]
    [InlineData(typeof(ExternalHomePage), PlaybackSourceMode.ExternalMediaControl)]
    public void GetRequiredMode_ReturnsModeOwnedByPage(Type pageType, PlaybackSourceMode expected)
    {
        Assert.Equal(expected, SettingsHomePageResolver.GetRequiredMode(pageType));
    }

    [Fact]
    public void GetRequiredMode_ReturnsNullForUnrelatedPage()
    {
        Assert.Null(SettingsHomePageResolver.GetRequiredMode(typeof(SystemPage)));
    }

    [Theory]
    [InlineData(PlaybackSourceMode.InternalPlayer, typeof(ExternalHomePage), typeof(HomePage))]
    [InlineData(PlaybackSourceMode.ExternalMediaControl, typeof(HomePage), typeof(ExternalHomePage))]
    public void Normalize_ReplacesIncompatibleHomePage(
        PlaybackSourceMode mode,
        Type requested,
        Type expected)
    {
        Assert.Equal(expected, SettingsHomePageResolver.Normalize(requested, mode));
    }

    [Fact]
    public void Normalize_PreservesUnrelatedPage()
    {
        Assert.Equal(
            typeof(SystemPage),
            SettingsHomePageResolver.Normalize(typeof(SystemPage), PlaybackSourceMode.ExternalMediaControl));
    }
}
