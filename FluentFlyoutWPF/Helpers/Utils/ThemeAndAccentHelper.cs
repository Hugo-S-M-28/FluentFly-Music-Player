using System;
using System.Windows;
using System.Windows.Media;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using Wpf.Ui.Appearance;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Theme Resource Lookups & Contrast Calculations

public static class ThemeResourceHelper
{
    public static bool IsDarkTheme()
        => ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark;

    public static Brush GetPrimaryTextBrush()
        => GetBrush("TextFillColorPrimaryBrush", SystemColors.ControlTextBrush);

    public static SolidColorBrush GetPrimaryTextSolidBrush()
        => GetSolidColorBrush("TextFillColorPrimaryBrush", SystemColors.ControlTextBrush);

    public static SolidColorBrush GetSecondaryTextSolidBrush()
        => GetSolidColorBrush("TextFillColorSecondaryBrush", SystemColors.GrayTextBrush);

    public static SolidColorBrush GetControlFillSecondarySolidBrush()
        => GetSolidColorBrush("ControlFillColorSecondaryBrush", SystemColors.ControlLightBrush);

    public static SolidColorBrush GetControlFillTertiarySolidBrush()
        => GetSolidColorBrush("ControlFillColorTertiaryBrush", SystemColors.ControlBrush);

    public static SolidColorBrush GetControlStrokeSolidBrush()
        => GetSolidColorBrush("ControlStrongStrokeColorDefaultBrush", SystemColors.ActiveBorderBrush);

    public static SolidColorBrush GetAccentDefaultSolidBrush()
        => GetSolidColorBrush("AccentFillColorDefaultBrush", SystemColors.HighlightBrush);

    public static readonly SolidColorBrush DarkContrastBrush = CreateFrozenBrush(Color.FromRgb(18, 18, 18));
    public static readonly SolidColorBrush LightContrastBrush = CreateFrozenBrush(Colors.White);

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public static SolidColorBrush GetContrastBrush(Color color)
    {
        double luminance = ((0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B)) / 255d;
        return luminance > 0.62
            ? DarkContrastBrush
            : LightContrastBrush;
    }

    private static Brush GetBrush(string key, Brush fallback)
        => Application.Current?.TryFindResource(key) as Brush ?? fallback;

    private static SolidColorBrush GetSolidColorBrush(string key, Brush fallback)
    {
        if (Application.Current?.TryFindResource(key) is SolidColorBrush brush)
            return brush;

        if (fallback is SolidColorBrush fallbackBrush)
            return fallbackBrush;

        return new SolidColorBrush(Colors.Gray);
    }
}

#endregion

#region Accent Palette Resolution & Color Adaptation

public static class AccentColorResolver
{
    public static AccentColorPalette ResolvePalette(
        UserSettings settings,
        SolidColorBrush? albumArtBrush = null)
    {
        var resolvedAlbumArtBrush =
            albumArtBrush ?? AccentColorState.AlbumArtAccentBrush;

        return ResolvePalette(
            settings,
            resolvedAlbumArtBrush,
            AccentColorState.HasReliableAlbumArtAccent);
    }

    public static AccentColorPalette ResolvePalette(
        UserSettings settings,
        SolidColorBrush? albumArtBrush,
        bool hasReliableAlbumArt)
    {
        return ResolvePalette(
            settings.UseAlbumArtAsAccentColor,
            settings.UseCustomAccentColor,
            settings.CustomAccentColorHex,
            hasReliableAlbumArt,
            albumArtBrush,
            ThemeResourceHelper.IsDarkTheme(),
            ThemeResourceHelper.GetPrimaryTextSolidBrush(),
            ThemeResourceHelper.GetSecondaryTextSolidBrush());
    }

    public static AccentColorPalette ResolvePalette(
        bool useAlbumArtAsAccentColor,
        bool useCustomAccentColor,
        string? customAccentColorHex,
        bool hasAlbumArt,
        SolidColorBrush? albumArtBrush,
        bool isDarkTheme,
        SolidColorBrush? neutralPrimaryBrush = null,
        SolidColorBrush? neutralSecondaryBrush = null)
    {
        var neutralPrimary = CloneFrozen(
            neutralPrimaryBrush ??
            (isDarkTheme
                ? new SolidColorBrush(Colors.White)
                : new SolidColorBrush(Color.FromRgb(18, 18, 18))));
        var neutralSecondary = CloneFrozen(
            neutralSecondaryBrush ?? new SolidColorBrush(Colors.Gray));

        AccentColorSource source = ResolveAccentSource(
            useAlbumArtAsAccentColor,
            useCustomAccentColor,
            customAccentColorHex,
            hasAlbumArt,
            albumArtBrush);

        SolidColorBrush accent = source switch
        {
            AccentColorSource.AlbumArt when albumArtBrush is not null =>
                CloneFrozen(albumArtBrush),
            AccentColorSource.Custom
                when TryParseCustomAccent(customAccentColorHex, out var customBrush) &&
                     customBrush is not null =>
                CloneFrozen(customBrush),
            _ => neutralSecondary
        };

        bool isAccentActive = source != AccentColorSource.Neutral;
        var readableAccent = EnsureReadableBrush(accent, isDarkTheme);
        var onAccent = CloneFrozen(
            ThemeResourceHelper.GetContrastBrush(accent.Color));
        var onReadableAccent = CloneFrozen(
            ThemeResourceHelper.GetContrastBrush(readableAccent.Color));

        return new AccentColorPalette(
            Source: source,
            IsAccentActive: isAccentActive,
            IsDarkTheme: isDarkTheme,
            AccentBrush: accent,
            ReadableAccentBrush: CloneFrozen(readableAccent),
            SecondaryAccentBrush: CreateVariant(
                accent.Color,
                isAccentActive ? 0.32 : 0.18),
            TertiaryAccentBrush: CreateVariant(
                accent.Color,
                isAccentActive ? 0.18 : 0.10),
            DisabledAccentBrush: CreateVariant(
                accent.Color,
                isAccentActive ? 0.45 : 0.35),
            OnAccentBrush: onAccent,
            OnReadableAccentBrush: onReadableAccent,
            OnAccentSecondaryBrush: CreateVariant(onAccent.Color, 0.78),
            OnAccentDisabledBrush: CreateVariant(onAccent.Color, 0.55),
            ReadableSecondaryBrush: CreateVariant(readableAccent.Color, 0.78),
            NeutralPrimaryBrush: neutralPrimary,
            NeutralSecondaryBrush: neutralSecondary);
    }

    public static AccentColorSource ResolveAccentSource(
        UserSettings settings,
        SolidColorBrush? albumArtBrush = null)
    {
        var resolvedAlbumArtBrush =
            albumArtBrush ?? AccentColorState.AlbumArtAccentBrush;

        return ResolveAccentSource(
            settings.UseAlbumArtAsAccentColor,
            settings.UseCustomAccentColor,
            settings.CustomAccentColorHex,
            AccentColorState.HasReliableAlbumArtAccent,
            resolvedAlbumArtBrush);
    }

    public static AccentColorSource ResolveAccentSource(
        bool useAlbumArtAsAccentColor,
        bool useCustomAccentColor,
        string? customAccentColorHex,
        bool hasAlbumArt,
        SolidColorBrush? albumArtBrush = null)
    {
        if (useAlbumArtAsAccentColor && hasAlbumArt && albumArtBrush is not null)
        {
            return AccentColorSource.AlbumArt;
        }

        if (useCustomAccentColor && TryParseCustomAccent(customAccentColorHex, out _))
        {
            return AccentColorSource.Custom;
        }

        return AccentColorSource.Neutral;
    }

    public static SolidColorBrush ResolveAccentBrush(
        UserSettings settings,
        SolidColorBrush? albumArtBrush = null)
        => ResolvePalette(settings, albumArtBrush).AccentBrush;

    public static bool TryParseCustomAccent(string? hex, out SolidColorBrush? brush)
    {
        brush = null;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        string cleaned = hex.Trim();
        if (cleaned.StartsWith("#"))
        {
            cleaned = cleaned.Substring(1);
        }

        if (cleaned.Length != 6 && cleaned.Length != 8)
        {
            return false;
        }

        foreach (char c in cleaned)
        {
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
            {
                return false;
            }
        }

        try
        {
            var color = (Color)ColorConverter.ConvertFromString(hex.StartsWith("#") ? hex : "#" + hex);
            brush = new SolidColorBrush(color);
            brush.Freeze();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static SolidColorBrush ResolveReadableAccentBrush(
        UserSettings settings,
        SolidColorBrush? brush,
        bool isDarkTheme)
        => ResolvePalette(
            settings.UseAlbumArtAsAccentColor,
            settings.UseCustomAccentColor,
            settings.CustomAccentColorHex,
            AccentColorState.HasReliableAlbumArtAccent,
            brush ?? AccentColorState.AlbumArtAccentBrush,
            isDarkTheme,
            ThemeResourceHelper.GetPrimaryTextSolidBrush(),
            ThemeResourceHelper.GetSecondaryTextSolidBrush()).ReadableAccentBrush;

    private static SolidColorBrush EnsureReadableBrush(SolidColorBrush inputBrush, bool isDarkTheme)
    {
        var color = inputBrush.Color;
        double luminance = GetLuminance(color);

        if (isDarkTheme && luminance < 0.16)
        {
            return CreateLuminanceAdjustedBrush(color, luminance, 0.32);
        }

        if (!isDarkTheme && luminance > 0.23)
        {
            return CreateLuminanceAdjustedBrush(color, luminance, 0.23);
        }

        return CloneFrozen(inputBrush);
    }

    private static SolidColorBrush CreateLuminanceAdjustedBrush(
        Color color,
        double currentLuminance,
        double targetLuminance)
    {
        Color adjusted;

        if (currentLuminance > targetLuminance)
        {
            double scale = currentLuminance <= 0
                ? 0
                : targetLuminance / currentLuminance;
            adjusted = Color.FromArgb(
                color.A,
                ScaleChannel(color.R, scale),
                ScaleChannel(color.G, scale),
                ScaleChannel(color.B, scale));
        }
        else
        {
            double blend = currentLuminance >= 1
                ? 0
                : (targetLuminance - currentLuminance) /
                  (1 - currentLuminance);
            adjusted = Color.FromArgb(
                color.A,
                BlendChannelTowardWhite(color.R, blend),
                BlendChannelTowardWhite(color.G, blend),
                BlendChannelTowardWhite(color.B, blend));
        }

        var brush = new SolidColorBrush(adjusted);
        brush.Freeze();
        return brush;
    }

    private static double GetLuminance(Color color)
        => ((0.2126 * color.R) +
            (0.7152 * color.G) +
            (0.0722 * color.B)) / 255d;

    private static byte ScaleChannel(byte channel, double scale)
        => (byte)Math.Clamp(
            (int)Math.Round(channel * scale),
            byte.MinValue,
            byte.MaxValue);

    private static byte BlendChannelTowardWhite(byte channel, double blend)
        => (byte)Math.Clamp(
            (int)Math.Round(channel + ((byte.MaxValue - channel) * blend)),
            byte.MinValue,
            byte.MaxValue);

    private static SolidColorBrush CreateVariant(Color color, double opacity)
    {
        var brush = new SolidColorBrush(color)
        {
            Opacity = opacity
        };
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush CloneFrozen(SolidColorBrush brush)
    {
        if (brush.IsFrozen)
        {
            return brush;
        }

        var clone = brush.CloneCurrentValue();
        clone.Freeze();
        return clone;
    }
}

#endregion

#region Application Accent Resource Synchronization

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

#endregion

#region Fallback Resource Bootstrapping

internal static class ThemeResourceBootstrapper
{
    private static readonly (string Key, Color Fallback)[] RequiredBrushes =
    [
        ("TextFillColorPrimaryBrush", Color.FromRgb(26, 26, 26)),
        ("TextFillColorSecondaryBrush", Color.FromRgb(95, 95, 95)),
        ("TextFillColorTertiaryBrush", Color.FromRgb(112, 112, 112))
    ];

    public static void Refresh()
    {
        ResourceDictionary? resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        foreach ((string key, Color fallback) in RequiredBrushes)
        {
            if (TryFindMergedResource(resources, key, out object? value) &&
                value is SolidColorBrush themeBrush)
            {
                resources[key] = themeBrush;
            }
            else if (resources[key] is not SolidColorBrush)
            {
                var brush = new SolidColorBrush(fallback);
                brush.Freeze();
                resources[key] = brush;
            }
        }
    }

    private static bool TryFindMergedResource(
        ResourceDictionary dictionary,
        object key,
        out object? value)
    {
        for (int index = dictionary.MergedDictionaries.Count - 1; index >= 0; index--)
        {
            ResourceDictionary merged = dictionary.MergedDictionaries[index];
            if (merged.Contains(key))
            {
                value = merged[key];
                return true;
            }

            if (TryFindMergedResource(merged, key, out value))
            {
                return true;
            }
        }

        value = null;
        return false;
    }
}

#endregion

#region MainWindow Accent Dynamic Styler

public class MainWindowAccentColorApplier
{
    private readonly MainWindow _mainWindow;
    private readonly Action _notifyAccentChanged;
    private readonly Action _updateNowPlayingForegrounds;
    private readonly UserSettings _settings;

    public MainWindowAccentColorApplier(
        MainWindow mainWindow,
        UserSettings settings,
        Action notifyAccentChanged,
        Action updateNowPlayingForegrounds)
    {
        _mainWindow = mainWindow;
        _settings = settings;
        _notifyAccentChanged = notifyAccentChanged;
        _updateNowPlayingForegrounds = updateNowPlayingForegrounds;
    }

    public void ApplyAccentColor(SolidColorBrush? brush, bool notifyOthers = false)
    {
        var palette = AccentColorResolver.ResolvePalette(
            _settings,
            brush,
            hasReliableAlbumArt: brush is not null);

        Action action = () =>
        {
            var primaryTextBrush = ThemeResourceHelper.GetPrimaryTextSolidBrush();
            var secondaryControlBrush = ThemeResourceHelper.GetControlFillSecondarySolidBrush();
            var tertiaryControlBrush = ThemeResourceHelper.GetControlFillTertiarySolidBrush();
            var strokeBrush = ThemeResourceHelper.GetControlStrokeSolidBrush();
            bool isDarkTheme = palette.IsDarkTheme;

            if (palette.IsAccentActive)
            {
                _mainWindow.ControlPlayPause.Background = palette.AccentBrush;
                _mainWindow.ControlPlayPause.Foreground = palette.OnAccentBrush;
                _mainWindow.ControlPlayPause.BorderThickness = new Thickness(0);
                
                _mainWindow.SymbolBack.Foreground = palette.ReadableAccentBrush;
                _mainWindow.SymbolForward.Foreground = palette.ReadableAccentBrush;
                _mainWindow.ControlBack.Foreground =
                    _mainWindow.ControlForward.Foreground =
                    _mainWindow.ControlRepeat.Foreground =
                    _mainWindow.ControlShuffle.Foreground = palette.ReadableAccentBrush;

                _mainWindow.ControlBack.Background = 
                    _mainWindow.ControlForward.Background = 
                    _mainWindow.ControlRepeat.Background = 
                    _mainWindow.ControlShuffle.Background = palette.TertiaryAccentBrush;
                _mainWindow.ControlBack.BorderBrush =
                    _mainWindow.ControlForward.BorderBrush =
                    _mainWindow.ControlRepeat.BorderBrush =
                    _mainWindow.ControlShuffle.BorderBrush = palette.ReadableAccentBrush;
                
                _mainWindow.Seekbar.Foreground = palette.AccentBrush;
                _mainWindow.SongImagePlaceholder.Foreground = palette.ReadableAccentBrush;

                _updateNowPlayingForegrounds();
            }
            else
            {
                var neutralPrimaryButtonBrush = isDarkTheme
                    ? tertiaryControlBrush
                    : ThemeResourceHelper.GetPrimaryTextSolidBrush();
                var neutralPrimaryButtonForeground = isDarkTheme
                    ? primaryTextBrush
                    : ThemeResourceHelper.GetContrastBrush(neutralPrimaryButtonBrush.Color);

                _mainWindow.ControlPlayPause.Background = neutralPrimaryButtonBrush;
                _mainWindow.ControlPlayPause.Foreground = neutralPrimaryButtonForeground;
                _mainWindow.ControlPlayPause.BorderBrush = strokeBrush;
                _mainWindow.ControlPlayPause.BorderThickness = isDarkTheme ? new Thickness(1) : new Thickness(0);

                _mainWindow.ControlBack.Background =
                    _mainWindow.ControlForward.Background =
                    _mainWindow.ControlRepeat.Background =
                    _mainWindow.ControlShuffle.Background = secondaryControlBrush;
                _mainWindow.ControlBack.BorderBrush =
                    _mainWindow.ControlForward.BorderBrush =
                    _mainWindow.ControlRepeat.BorderBrush =
                    _mainWindow.ControlShuffle.BorderBrush = strokeBrush;
                
                _mainWindow.SymbolBack.Foreground = primaryTextBrush;
                _mainWindow.SymbolForward.Foreground = primaryTextBrush;
                _mainWindow.ControlBack.Foreground =
                    _mainWindow.ControlForward.Foreground =
                    _mainWindow.ControlRepeat.Foreground =
                    _mainWindow.ControlShuffle.Foreground = primaryTextBrush;
                
                _mainWindow.Seekbar.Foreground = ThemeResourceHelper.GetSecondaryTextSolidBrush();
                _mainWindow.SongImagePlaceholder.Foreground = primaryTextBrush;
            }

            if (notifyOthers)
            {
                _notifyAccentChanged();
            }
        };

        if (_mainWindow.Dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            _ = _mainWindow.Dispatcher.InvokeAsync(action);
        }
    }
}

#endregion

#region Public Facade API

public static class ThemeAndAccentHelper
{
    public static bool IsDarkTheme() => ThemeResourceHelper.IsDarkTheme();
    public static SolidColorBrush GetPrimaryTextSolidBrush() => ThemeResourceHelper.GetPrimaryTextSolidBrush();
    public static SolidColorBrush GetSecondaryTextSolidBrush() => ThemeResourceHelper.GetSecondaryTextSolidBrush();
    public static void RefreshAccentResources(UserSettings settings) => AccentResourceHelper.RefreshAccentResources(settings);
}

#endregion
