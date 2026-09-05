using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using System.Windows;
using System.Windows.Media;
using Xunit;

namespace FluentFlyout.Tests;

[CollectionDefinition("AccentColorResolver", DisableParallelization = true)]
public sealed class AccentColorResolverCollectionDefinition
{
}

[Collection("AccentColorResolver")]
public class AccentColorResolverTests
{
    [Fact]
    public void ResolveAccentBrush_AlbumArtActive_WinsOverCustom()
    {
        var settings = new UserSettings
        {
            UseAlbumArtAsAccentColor = true,
            UseCustomAccentColor = true,
            CustomAccentColorHex = "#FF5733"
        };
        SetAlbumArtAccentState(true);
        var albumBrush = CreateBrush("#123456");

        var resolved = AccentColorResolver.ResolveAccentBrush(settings, albumBrush);

        Assert.Equal(AccentColorSource.AlbumArt, AccentColorResolver.ResolveAccentSource(settings, albumBrush));
        Assert.Equal(albumBrush.Color, resolved.Color);
        SetAlbumArtAccentState(false);
    }

    [Fact]
    public void ResolveAccentBrush_AlbumArtUnavailable_UsesCustom()
    {
        var settings = new UserSettings
        {
            UseAlbumArtAsAccentColor = true,
            UseCustomAccentColor = true,
            CustomAccentColorHex = "#FF5733"
        };
        SetAlbumArtAccentState(false);

        var resolved = AccentColorResolver.ResolveAccentBrush(settings);

        Assert.Equal(AccentColorSource.Custom, AccentColorResolver.ResolveAccentSource(settings));
        Assert.Equal(CreateBrush("#FF5733").Color, resolved.Color);
    }

    [Fact]
    public void ResolveAccentBrush_InvalidCustom_FallsBackToNeutral()
    {
        var settings = new UserSettings
        {
            UseAlbumArtAsAccentColor = false,
            UseCustomAccentColor = true,
            CustomAccentColorHex = "not-a-color"
        };
        SetAlbumArtAccentState(false);

        var resolved = AccentColorResolver.ResolveAccentBrush(settings);
        var neutral = ThemeResourceHelper.GetSecondaryTextSolidBrush();

        Assert.Equal(AccentColorSource.Neutral, AccentColorResolver.ResolveAccentSource(settings));
        Assert.Equal(neutral.Color, resolved.Color);
    }

    [Fact]
    public void ResolveAccentBrush_NoAccentOptions_ReturnsNeutral()
    {
        var settings = new UserSettings
        {
            UseAlbumArtAsAccentColor = false,
            UseCustomAccentColor = false,
            CustomAccentColorHex = "#00FF00"
        };
        SetAlbumArtAccentState(false);

        var resolved = AccentColorResolver.ResolveAccentBrush(settings);
        var neutral = ThemeResourceHelper.GetSecondaryTextSolidBrush();

        Assert.Equal(AccentColorSource.Neutral, AccentColorResolver.ResolveAccentSource(settings));
        Assert.Equal(neutral.Color, resolved.Color);
    }

    [Fact]
    public void ResolveAccentBrush_AlbumArtEnabledWithoutAlbumArt_NeverReturnsSystemBlueFallback()
    {
        var settings = new UserSettings
        {
            UseAlbumArtAsAccentColor = true,
            UseCustomAccentColor = false
        };
        SetAlbumArtAccentState(false);

        var resolved = AccentColorResolver.ResolveAccentBrush(settings);

        Assert.Equal(AccentColorSource.Neutral, AccentColorResolver.ResolveAccentSource(settings));
        Assert.NotEqual(Colors.RoyalBlue, resolved.Color);
        Assert.NotEqual(Colors.DeepSkyBlue, resolved.Color);
        Assert.NotEqual(Colors.DodgerBlue, resolved.Color);
    }

    [Fact]
    public void ResolveAccentSource_FollowsAlbumArtCustomNeutralPriority()
    {
        var albumBrush = CreateBrush("#123456");

        Assert.Equal(
            AccentColorSource.AlbumArt,
            AccentColorResolver.ResolveAccentSource(
                useAlbumArtAsAccentColor: true,
                useCustomAccentColor: true,
                customAccentColorHex: "#FF5733",
                hasAlbumArt: true,
                albumArtBrush: albumBrush));

        Assert.Equal(
            AccentColorSource.Custom,
            AccentColorResolver.ResolveAccentSource(
                useAlbumArtAsAccentColor: true,
                useCustomAccentColor: true,
                customAccentColorHex: "#FF5733",
                hasAlbumArt: false,
                albumArtBrush: albumBrush));

        Assert.Equal(
            AccentColorSource.Custom,
            AccentColorResolver.ResolveAccentSource(
                useAlbumArtAsAccentColor: true,
                useCustomAccentColor: true,
                customAccentColorHex: "#FF5733",
                hasAlbumArt: true,
                albumArtBrush: null));

        Assert.Equal(
            AccentColorSource.Custom,
            AccentColorResolver.ResolveAccentSource(
                useAlbumArtAsAccentColor: false,
                useCustomAccentColor: true,
                customAccentColorHex: "#FF5733",
                hasAlbumArt: true,
                albumArtBrush: albumBrush));

        Assert.Equal(
            AccentColorSource.Neutral,
            AccentColorResolver.ResolveAccentSource(
                useAlbumArtAsAccentColor: false,
                useCustomAccentColor: true,
                customAccentColorHex: "not-a-color",
                hasAlbumArt: true,
                albumArtBrush: albumBrush));
    }

    [Fact]
    public void ResolvePalette_CentralizesPriorityAndBrushVariants()
    {
        var albumBrush = CreateBrush("#345678");
        var neutralPrimary = CreateBrush("#F5F5F5");
        var neutralSecondary = CreateBrush("#A0A0A0");

        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: true,
            useCustomAccentColor: true,
            customAccentColorHex: "#FF5733",
            hasAlbumArt: true,
            albumArtBrush: albumBrush,
            isDarkTheme: true,
            neutralPrimaryBrush: neutralPrimary,
            neutralSecondaryBrush: neutralSecondary);

        Assert.Equal(AccentColorSource.AlbumArt, palette.Source);
        Assert.True(palette.IsAccentActive);
        Assert.Equal(albumBrush.Color, palette.AccentBrush.Color);
        Assert.Equal(0.32, palette.SecondaryAccentBrush.Opacity, 3);
        Assert.Equal(0.18, palette.TertiaryAccentBrush.Opacity, 3);
        Assert.Equal(0.45, palette.DisabledAccentBrush.Opacity, 3);
        Assert.True(palette.AccentBrush.IsFrozen);
        Assert.True(palette.ReadableAccentBrush.IsFrozen);
        Assert.True(palette.OnAccentBrush.IsFrozen);
    }

    [Fact]
    public void ResolvePalette_UnreliableAlbumArtFallsBackToValidCustomColor()
    {
        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: true,
            useCustomAccentColor: true,
            customAccentColorHex: "#FF5733",
            hasAlbumArt: false,
            albumArtBrush: CreateBrush("#345678"),
            isDarkTheme: true);

        Assert.Equal(AccentColorSource.Custom, palette.Source);
        Assert.Equal(CreateBrush("#FF5733").Color, palette.AccentBrush.Color);
    }

    [Fact]
    public void ResolvePalette_DarkThemeLightensAccentWithoutReplacingItsHue()
    {
        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: false,
            useCustomAccentColor: true,
            customAccentColorHex: "#120509",
            hasAlbumArt: false,
            albumArtBrush: null,
            isDarkTheme: true);

        Assert.Equal(CreateBrush("#120509").Color, palette.AccentBrush.Color);
        Assert.NotEqual(Colors.White, palette.ReadableAccentBrush.Color);
        Assert.True(palette.ReadableAccentBrush.Color.R >
                    palette.ReadableAccentBrush.Color.B);
        Assert.True(palette.ReadableAccentBrush.Color.B >
                    palette.ReadableAccentBrush.Color.G);
        Assert.True(GetLuminance(palette.ReadableAccentBrush.Color) >= 0.16);
    }

    [Fact]
    public void ResolvePalette_LightThemeDarkensAccentWithoutReplacingItsHue()
    {
        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: true,
            useCustomAccentColor: false,
            customAccentColorHex: null,
            hasAlbumArt: true,
            albumArtBrush: CreateBrush("#D97732"),
            isDarkTheme: false);

        Assert.Equal(AccentColorSource.AlbumArt, palette.Source);
        Assert.Equal(CreateBrush("#D97732").Color, palette.AccentBrush.Color);
        Assert.NotEqual(
            Color.FromRgb(18, 18, 18),
            palette.ReadableAccentBrush.Color);
        Assert.True(palette.ReadableAccentBrush.Color.R >
                    palette.ReadableAccentBrush.Color.G);
        Assert.True(palette.ReadableAccentBrush.Color.G >
                    palette.ReadableAccentBrush.Color.B);
        Assert.True(GetLuminance(palette.ReadableAccentBrush.Color) <= 0.231);
    }

    [Theory]
    [InlineData("#FF5733")]
    [InlineData("#CCFF5733")]
    public void TryParseCustomAccent_ValidHex_ReturnsTrue(string hex)
    {
        var parsed = AccentColorResolver.TryParseCustomAccent(hex, out var brush);

        Assert.True(parsed);
        Assert.NotNull(brush);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("#XYZ123")]
    [InlineData("#1234567")]
    public void TryParseCustomAccent_InvalidHex_ReturnsFalse(string hex)
    {
        var parsed = AccentColorResolver.TryParseCustomAccent(hex, out var brush);

        Assert.False(parsed);
        Assert.Null(brush);
    }

    [Fact]
    public void AccentResources_PreserveFillAccentAndUseContrastingText()
    {
        var resources = new System.Windows.ResourceDictionary();
        var inputAccent = new SolidColorBrush(Colors.White);
        inputAccent.Freeze();

        AccentResourceHelper.ApplyAccentResources(
            resources,
            inputAccent,
            useAccent: true);

        var background = Assert.IsType<SolidColorBrush>(
            resources["AccentFillColorDefaultBrush"]);
        var foreground = Assert.IsType<SolidColorBrush>(
            resources["TextOnAccentFillColorPrimaryBrush"]);
        var expectedForeground = ThemeResourceHelper.GetContrastBrush(
            inputAccent.Color);

        Assert.Equal(inputAccent.Color, background.Color);
        Assert.Equal(expectedForeground.Color, foreground.Color);
    }

    [Fact]
    public void AccentResources_PublishTheResolvedPaletteWithoutRecalculation()
    {
        var resources = new System.Windows.ResourceDictionary();
        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: false,
            useCustomAccentColor: true,
            customAccentColorHex: "#336699",
            hasAlbumArt: false,
            albumArtBrush: null,
            isDarkTheme: true);

        AccentResourceHelper.ApplyPaletteResources(resources, palette);

        Assert.Same(
            palette.AccentBrush,
            resources["AccentFillColorDefaultBrush"]);
        Assert.Same(
            palette.ReadableAccentBrush,
            resources["AccentTextFillColorPrimaryBrush"]);
        Assert.Same(
            palette.OnAccentBrush,
            resources["TextOnAccentFillColorPrimaryBrush"]);
        Assert.Same(
            palette.TertiaryAccentBrush,
            resources["NavigationViewItemBackgroundSelectedLeftFluent"]);
        Assert.Equal(
            palette.AccentBrush.Color,
            Assert.IsType<Color>(resources["SystemAccentColorPrimary"]));
        Assert.Equal(
            palette.SecondaryAccentBrush.Color,
            Assert.IsType<Color>(resources["SystemAccentColorSecondary"]));
        Assert.Equal(
            palette.TertiaryAccentBrush.Color,
            Assert.IsType<Color>(resources["SystemAccentColorTertiary"]));
    }

    [Fact]
    public void ResolvePalette_ReliableFlagWithoutBrush_FallsBackToCustom()
    {
        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: true,
            useCustomAccentColor: true,
            customAccentColorHex: "#FF5733",
            hasAlbumArt: true,
            albumArtBrush: null,
            isDarkTheme: true);

        Assert.Equal(AccentColorSource.Custom, palette.Source);
        Assert.Equal(CreateBrush("#FF5733").Color, palette.AccentBrush.Color);
        Assert.True(palette.IsAccentActive);
    }

    [Fact]
    public void ResolvePalette_ReliableFlagWithoutBrushAndNoCustom_FallsBackToNeutral()
    {
        var neutral = CreateBrush("#808080");
        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: true,
            useCustomAccentColor: false,
            customAccentColorHex: null,
            hasAlbumArt: true,
            albumArtBrush: null,
            isDarkTheme: true,
            neutralSecondaryBrush: neutral);

        Assert.Equal(AccentColorSource.Neutral, palette.Source);
        Assert.Equal(neutral.Color, palette.AccentBrush.Color);
        Assert.False(palette.IsAccentActive);
    }

    private static SolidColorBrush CreateBrush(string hex)
        => new((Color)ColorConverter.ConvertFromString(hex)!);

    private static double GetLuminance(Color color)
        => ((0.2126 * color.R) +
            (0.7152 * color.G) +
            (0.0722 * color.B)) / 255d;

    private static void SetAlbumArtAccentState(bool hasAlbumArt)
    {
        if (hasAlbumArt)
        {
            AccentColorState.SetAlbumArtAccent(
                CreateBrush("#345678"),
                isReliable: true);
        }
        else
        {
            AccentColorState.Clear();
        }
    }

    [Fact]
    public void ApplyPaletteResources_SetsAccentButtonTokensForWpfUiButtons()
    {
        var dict = new ResourceDictionary();
        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: false,
            useCustomAccentColor: true,
            customAccentColorHex: "#501064",
            hasAlbumArt: false,
            albumArtBrush: null,
            isDarkTheme: true);

        AccentResourceHelper.ApplyPaletteResources(dict, palette);

        Assert.True(dict.Contains("AccentButtonBackground"));
        Assert.True(dict.Contains("AccentButtonForeground"));
        Assert.True(dict.Contains("AccentButtonBackgroundPointerOver"));
        Assert.True(dict.Contains("AccentButtonBackgroundPressed"));
        Assert.True(dict.Contains("AccentButtonForegroundPointerOver"));

        var bg = Assert.IsType<SolidColorBrush>(dict["AccentButtonBackground"]);
        var fg = Assert.IsType<SolidColorBrush>(dict["AccentButtonForeground"]);

        Assert.Equal(palette.AccentBrush.Color, bg.Color);
        Assert.Equal(palette.OnAccentBrush.Color, fg.Color);
    }
}
