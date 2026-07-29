using System.Windows.Media;

namespace FluentFlyoutWPF.Models.ColorModels;

public enum AccentColorSource
{
    AlbumArt,
    Custom,
    Neutral
}

/// <summary>
/// Immutable, fully resolved color contract consumed by views and ViewModels.
/// Every brush is frozen by <see cref="AccentColorResolver"/> before publication.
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
