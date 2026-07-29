using System.Windows;

namespace FluentFlyoutWPF.Models.PagesModels;

/// <summary>
/// Calculates the presentation state for the internal-player home page.
/// Keeping the breakpoints and layout decisions here lets the view bind to a
/// complete, immutable description instead of mutating visual elements.
/// </summary>
public sealed record HomePageModel(
    double CompactBreakpoint = 768,
    double PlaylistWidth = 380,
    double ReducedPlaylistWidth = 260,
    double ReducedPlaylistBreakpoint = 1200)
{
    public HomePageLayout CalculateLayout(double availableWidth, bool isPlaylistVisible)
    {
        availableWidth = double.IsFinite(availableWidth)
            ? Math.Max(0, availableWidth)
            : 0;

        bool isCompact = availableWidth < CompactBreakpoint;
        double lyricsWidthRatio = isPlaylistVisible ? 1.5 : 2.0;
        double playlistWidth = isCompact || !isPlaylistVisible
            ? 0
            : availableWidth < ReducedPlaylistBreakpoint
                ? ReducedPlaylistWidth
                : PlaylistWidth;

        return new HomePageLayout(
            IsCompact: isCompact,
            IsPlaylistVisible: isPlaylistVisible,
            LyricsWidthRatio: lyricsWidthRatio,
            HomeCoverHostColumnWidth: new GridLength(1, GridUnitType.Star),
            HomeLyricsHostColumnWidth: isCompact
                ? new GridLength(0)
                : new GridLength(lyricsWidthRatio, GridUnitType.Star),
            HomePlaylistHostColumnWidth: isPlaylistVisible
                ? isCompact
                    ? new GridLength(1, GridUnitType.Star)
                    : new GridLength(playlistWidth)
                : new GridLength(0),
            MainContentColumnSpan: isPlaylistVisible && isCompact ? 1 : isPlaylistVisible ? 2 : 3,
            MainContentMargin: isPlaylistVisible && !isCompact
                ? new Thickness(0, 0, 16, 0)
                : new Thickness(0),
            NowPlayingPrimaryRowHeight: isCompact
                ? GridLength.Auto
                : new GridLength(1, GridUnitType.Star),
            NowPlayingSecondaryRowHeight: isCompact
                ? new GridLength(1, GridUnitType.Star)
                : new GridLength(0),
            NowPlayingCoverColumnWidth: new GridLength(1, GridUnitType.Star),
            NowPlayingLyricsColumnWidth: isCompact
                ? new GridLength(0)
                : new GridLength(lyricsWidthRatio, GridUnitType.Star),
            CoverRow: 0,
            CoverColumn: 0,
            CoverColumnSpan: isCompact ? 2 : 1,
            CoverMargin: isCompact
                ? new Thickness(12, 8, 12, 12)
                : new Thickness(16, 16, 24, 16),
            LyricsRow: isCompact ? 1 : 0,
            LyricsColumn: isCompact ? 0 : 1,
            LyricsColumnSpan: isCompact ? 2 : 1,
            LyricsMargin: isCompact ? new Thickness(0, 8, 0, 0) : new Thickness(0),
            LyricsPadding: isCompact ? new Thickness(16) : new Thickness(28),
            LyricsMinHeight: isCompact ? 0 : 420);
    }
}

public sealed record HomePageLayout(
    bool IsCompact,
    bool IsPlaylistVisible,
    double LyricsWidthRatio,
    GridLength HomeCoverHostColumnWidth,
    GridLength HomeLyricsHostColumnWidth,
    GridLength HomePlaylistHostColumnWidth,
    int MainContentColumnSpan,
    Thickness MainContentMargin,
    GridLength NowPlayingPrimaryRowHeight,
    GridLength NowPlayingSecondaryRowHeight,
    GridLength NowPlayingCoverColumnWidth,
    GridLength NowPlayingLyricsColumnWidth,
    int CoverRow,
    int CoverColumn,
    int CoverColumnSpan,
    Thickness CoverMargin,
    int LyricsRow,
    int LyricsColumn,
    int LyricsColumnSpan,
    Thickness LyricsMargin,
    Thickness LyricsPadding,
    double LyricsMinHeight);
