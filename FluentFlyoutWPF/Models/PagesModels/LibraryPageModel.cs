using FluentFlyoutWPF.Models.ControlsModels;

namespace FluentFlyoutWPF.Models.PagesModels;

#region Appearance & Layout Rules

public static class LibraryAppearanceRules
{
    public const double DefaultGridItemSize = 160;
    public const double DefaultTrackIconSize = 40;
    public const double DefaultCornerRadius = 12;
    public const double MinimumGridItemSize = 100;
    public const double MaximumGridItemSize = 250;
    public const double MinimumTrackIconSize = 32;
    public const double MaximumTrackIconSize = 96;
    public const double MinimumCornerRadius = 0;
    public const double MaximumCornerRadius = 32;
    public const double GridItemSizeStep = 10;
    public const double TrackIconSizeStep = 4;
    public const double CornerRadiusStep = 2;

    public static LibraryAppearanceProfile DefaultProfile { get; } = new(
        DefaultGridItemSize,
        DefaultTrackIconSize,
        DefaultCornerRadius);

    public static double NormalizeGridItemSize(double value) =>
        Normalize(value, MinimumGridItemSize, MaximumGridItemSize, GridItemSizeStep, DefaultGridItemSize);

    public static double NormalizeTrackIconSize(double value) =>
        Normalize(value, MinimumTrackIconSize, MaximumTrackIconSize, TrackIconSizeStep, DefaultTrackIconSize);

    public static double NormalizeCornerRadius(double value) =>
        Normalize(value, MinimumCornerRadius, MaximumCornerRadius, CornerRadiusStep, DefaultCornerRadius);

    public static LibraryAppearanceProfile Normalize(LibraryAppearanceProfile profile) => new(
        NormalizeGridItemSize(profile.GridItemSize),
        NormalizeTrackIconSize(profile.TrackIconSize),
        NormalizeCornerRadius(profile.CornerRadius));

    public static bool IsDefault(LibraryAppearanceProfile profile) =>
        Normalize(profile) == DefaultProfile;

    public static double GetGridPreviewSize(double value) =>
        Interpolate(NormalizeGridItemSize(value), MinimumGridItemSize, MaximumGridItemSize, 58, 102);

    public static double GetTrackPreviewSize(double value) =>
        Interpolate(NormalizeTrackIconSize(value), MinimumTrackIconSize, MaximumTrackIconSize, 28, 54);

    public static double GetCornerPreviewRadius(double value) =>
        Interpolate(NormalizeCornerRadius(value), MinimumCornerRadius, MaximumCornerRadius, 0, 22);

    public static double ScaleCornerRadius(double cornerRadius, double referenceSize, double targetSize)
    {
        if (!double.IsFinite(referenceSize) || referenceSize <= 0 ||
            !double.IsFinite(targetSize) || targetSize <= 0)
        {
            return 0;
        }

        double normalizedRadius = NormalizeCornerRadius(cornerRadius);
        double scaledRadius = normalizedRadius * targetSize / referenceSize;
        return Math.Clamp(scaledRadius, MinimumCornerRadius, targetSize / 2d);
    }

    private static double Normalize(
        double value,
        double minimum,
        double maximum,
        double step,
        double fallback)
    {
        if (!double.IsFinite(value))
        {
            return fallback;
        }

        double clamped = Math.Clamp(value, minimum, maximum);
        double snapped = minimum + (Math.Round(
            (clamped - minimum) / step,
            MidpointRounding.AwayFromZero) * step);
        return Math.Clamp(snapped, minimum, maximum);
    }

    private static double Interpolate(
        double value,
        double minimum,
        double maximum,
        double outputMinimum,
        double outputMaximum)
    {
        double progress = (value - minimum) / (maximum - minimum);
        return outputMinimum + ((outputMaximum - outputMinimum) * progress);
    }
}

public readonly record struct LibraryAppearanceProfile(
    double GridItemSize,
    double TrackIconSize,
    double CornerRadius);

public sealed record LibraryPageModel(
    double DefaultGridItemSize = LibraryAppearanceRules.DefaultGridItemSize,
    double DefaultTrackIconSize = LibraryAppearanceRules.DefaultTrackIconSize,
    double DefaultCornerRadius = LibraryAppearanceRules.DefaultCornerRadius,
    double MinimumGridItemSize = LibraryAppearanceRules.MinimumGridItemSize,
    double MaximumGridItemSize = LibraryAppearanceRules.MaximumGridItemSize,
    double MinimumTrackIconSize = LibraryAppearanceRules.MinimumTrackIconSize,
    double MaximumTrackIconSize = LibraryAppearanceRules.MaximumTrackIconSize,
    double MinimumCornerRadius = LibraryAppearanceRules.MinimumCornerRadius,
    double MaximumCornerRadius = LibraryAppearanceRules.MaximumCornerRadius,
    double AlphabetNotificationDurationSeconds = 4,
    double CompactBreakpoint = 900)
{
    public double ClampGridItemSize(double value) =>
        LibraryAppearanceRules.NormalizeGridItemSize(value);

    public double ClampTrackIconSize(double value) =>
        LibraryAppearanceRules.NormalizeTrackIconSize(value);

    public double ClampCornerRadius(double value) =>
        LibraryAppearanceRules.NormalizeCornerRadius(value);

    public static string GetEmptyAlphabetMessageKey(int tabIndex) => tabIndex switch
    {
        1 => "Lib_NoAlbumsForLetterFormat",
        2 => "Lib_NoArtistsForLetterFormat",
        _ => "Lib_NoSongsForLetterFormat"
    };

    public static string GetAlphabetGroupName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "#";
        }

        string normalized = value.TrimStart().Normalize(
            System.Text.NormalizationForm.FormD);
        foreach (char character in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(character)
                == System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            return char.IsLetter(character)
                ? char.ToUpperInvariant(character).ToString()
                : "#";
        }

        return "#";
    }

    public LibraryPageLayout CalculateLayout(double availableWidth, bool isPlaylistVisible)
    {
        availableWidth = double.IsFinite(availableWidth) ? Math.Max(0, availableWidth) : 0;
        bool isCompact = availableWidth < CompactBreakpoint;
        bool showPlaylistExclusively = isCompact && isPlaylistVisible;
        double pageMargin = availableWidth switch
        {
            < 760 => 12,
            < 1200 => 18,
            < 1700 => 24,
            _ => 28
        };
        double contentWidth = Math.Max(0, availableWidth - (pageMargin * 2));

        return new LibraryPageLayout(
            IsCompact: isCompact,
            IsPlaylistVisible: isPlaylistVisible,
            ShowPlaylistExclusively: showPlaylistExclusively,
            ShowAlphabetIndex: !isCompact,
            PlaylistWidth: showPlaylistExclusively
                ? contentWidth
                : !isCompact && isPlaylistVisible
                    ? Math.Min(
                        contentWidth,
                        PlaylistLayoutRules.GetDesktopPanelWidth(availableWidth))
                : 0,
            MainContentColumnSpan: isCompact ? 3 : isPlaylistVisible ? 1 : 2,
            PageMargin: pageMargin);
    }
}

public sealed record LibraryPageLayout(
    bool IsCompact,
    bool IsPlaylistVisible,
    bool ShowPlaylistExclusively,
    bool ShowAlphabetIndex,
    double PlaylistWidth,
    int MainContentColumnSpan,
    double PageMargin);

#endregion

#region Flat Entries & Projections

public abstract class LibraryItemEntry
{
    public bool IsHeader { get; protected set; }
}

public sealed class LibraryGroupHeaderEntry : LibraryItemEntry
{
    public string Title { get; }

    public LibraryGroupHeaderEntry(string title)
    {
        IsHeader = true;
        Title = title;
    }
}

public sealed class LibraryAlbumEntry : LibraryItemEntry
{
    public LibraryAlbum Album { get; }

    public LibraryAlbumEntry(LibraryAlbum album)
    {
        IsHeader = false;
        Album = album;
    }
}

public sealed class LibraryArtistEntry : LibraryItemEntry
{
    public LibraryArtist Artist { get; }

    public LibraryArtistEntry(LibraryArtist artist)
    {
        IsHeader = false;
        Artist = artist;
    }
}

internal readonly record struct LibraryAlbumProjectionSnapshot(
    LibraryAlbum Album,
    string Title,
    string Artist,
    string SearchIndex,
    TimeSpan Duration,
    int PlayCount,
    bool HasLyrics);

internal readonly record struct LibraryArtistProjectionSnapshot(
    LibraryArtist Artist,
    string Name,
    string SearchIndex,
    TimeSpan Duration,
    int PlayCount,
    bool HasLyrics);

#endregion
