using System.Windows;
using System.Windows.Media;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.ViewModels;

namespace FluentFlyoutWPF.Classes.Utils;

internal static class AccentResourceHelper
{
    public static void RefreshAccentResources(UserSettings settings)
    {
        if (Application.Current == null)
            return;

        var palette = AccentColorResolver.ResolvePalette(settings);
        ApplyPaletteResources(Application.Current.Resources, palette);
    }

    internal static void ApplyAccentResources(
        ResourceDictionary resources,
        SolidColorBrush accentBrush,
        bool useAccent)
    {
        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: useAccent,
            useCustomAccentColor: false,
            customAccentColorHex: null,
            hasAlbumArt: useAccent,
            albumArtBrush: accentBrush,
            isDarkTheme: ThemeResourceHelper.IsDarkTheme(),
            neutralPrimaryBrush: ThemeResourceHelper.GetPrimaryTextSolidBrush(),
            neutralSecondaryBrush: accentBrush);
        ApplyPaletteResources(resources, palette);
    }

    internal static void ApplyPaletteResources(
        ResourceDictionary resources,
        AccentColorPalette palette)
    {
        Set(resources, "AccentFillColorDefaultBrush", palette.AccentBrush);
        Set(resources, "AccentFillColorSecondaryBrush", palette.SecondaryAccentBrush);
        Set(resources, "AccentFillColorTertiaryBrush", palette.TertiaryAccentBrush);
        Set(resources, "AccentFillColorDisabledBrush", palette.DisabledAccentBrush);
        Set(
            resources,
            "AccentFillColorSelectedTextBackgroundBrush",
            palette.SecondaryAccentBrush);
        Set(resources, "AccentTextFillColorPrimaryBrush", palette.ReadableAccentBrush);
        Set(resources, "AccentTextFillColorSecondaryBrush", palette.ReadableAccentBrush);
        Set(resources, "TextOnAccentFillColorPrimaryBrush", palette.OnAccentBrush);
        Set(
            resources,
            "TextOnAccentFillColorSecondaryBrush",
            palette.OnAccentSecondaryBrush);
        Set(
            resources,
            "TextOnAccentFillColorDisabledBrush",
            palette.OnAccentDisabledBrush);
        Set(resources, "SystemAccentColorPrimaryBrush", palette.AccentBrush);
        Set(resources, "SystemAccentColorSecondaryBrush", palette.SecondaryAccentBrush);
        Set(resources, "SystemAccentColorTertiaryBrush", palette.TertiaryAccentBrush);
        // WPF-UI's TextBox template uses the color resources for its focused
        // underline, rather than the corresponding brush resources.  Publish
        // both variants so native controls cannot fall back to Windows blue.
        Set(resources, "SystemAccentColorPrimary", palette.AccentBrush.Color);
        Set(resources, "SystemAccentColorSecondary", palette.SecondaryAccentBrush.Color);
        Set(resources, "SystemAccentColorTertiary", palette.TertiaryAccentBrush.Color);
        Set(resources, "SystemAccentColor", palette.AccentBrush.Color);
        Set(
            resources,
            "NavigationViewSelectionIndicatorForeground",
            palette.ReadableAccentBrush);
        Set(
            resources,
            "NavigationViewItemBackgroundSelectedLeftFluent",
            palette.TertiaryAccentBrush);
    }

    private static void Set(ResourceDictionary resources, object key, object value)
    {
        resources[key] = value;
    }

}
