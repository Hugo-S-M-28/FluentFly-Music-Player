using System.Windows.Media;

namespace FluentFlyoutWPF.Contracts;

public enum AccentColorSource
{
    AlbumArt,
    Custom,
    Neutral
}

/// <summary>
/// Frozen presentation resources produced by the accent presentation adapter.
/// This contract intentionally lives outside the deterministic Models layer.
/// </summary>
public sealed record AccentColorPalette(
    AccentColorSource Source,
    bool IsAccentActive,
    bool IsDarkTheme,
    SolidColorBrush AccentBrush,
    SolidColorBrush ReadableAccentBrush,
    SolidColorBrush SecondaryAccentBrush,
    SolidColorBrush TertiaryAccentBrush,
    SolidColorBrush DisabledAccentBrush,
    SolidColorBrush OnAccentBrush,
    SolidColorBrush OnReadableAccentBrush,
    SolidColorBrush OnAccentSecondaryBrush,
    SolidColorBrush OnAccentDisabledBrush,
    SolidColorBrush ReadableSecondaryBrush,
    SolidColorBrush NeutralPrimaryBrush,
    SolidColorBrush NeutralSecondaryBrush);
