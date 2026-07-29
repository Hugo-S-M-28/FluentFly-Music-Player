using System;
using System.Windows;
using System.Windows.Media;
using FluentFlyoutWPF.Models.ColorModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;

namespace FluentFlyoutWPF.Classes.Utils;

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

    public static bool ShouldUseAccent(
        UserSettings settings,
        SolidColorBrush? albumArtBrush = null)
        => ResolvePalette(settings, albumArtBrush).IsAccentActive;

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

    public static SolidColorBrush EnsureReadableBrush(SolidColorBrush inputBrush, bool isDarkTheme)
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
