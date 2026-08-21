using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using System;

namespace FluentFlyoutWPF.Models.PagesModels;

#region Home Page Model

/// <summary>
/// Calculates the presentation state for the internal-player home page.
/// Keeping the breakpoints and layout decisions here lets the view bind to a
/// complete, immutable description instead of mutating visual elements.
/// </summary>
public sealed record HomePageModel(
    double CompactBreakpoint = 768,
    double PlaylistWidth = PlaylistLayoutRules.WidePanelWidth,
    double ReducedPlaylistWidth = PlaylistLayoutRules.ReducedPanelWidth,
    double ReducedPlaylistBreakpoint = PlaylistLayoutRules.ReducedPanelBreakpoint)
{
    #region Layout Calculations

    public HomePageLayoutState CalculateLayout(
        double availableWidth,
        bool isPlaylistVisible)
    {
        availableWidth =
            double.IsFinite(availableWidth)
                ? Math.Max(0, availableWidth)
                : 0;

        bool isCompact =
            availableWidth < CompactBreakpoint;

        double lyricsWidthRatio =
            isPlaylistVisible
                ? 1.5
                : 2.0;

        double playlistWidth =
            isCompact || !isPlaylistVisible
                ? 0
                : PlaylistLayoutRules.GetDesktopPanelWidth(
                    availableWidth,
                    ReducedPlaylistWidth,
                    PlaylistWidth,
                    ReducedPlaylistBreakpoint);

        return new HomePageLayoutState(
            IsCompact: isCompact,
            IsPlaylistVisible: isPlaylistVisible,
            LyricsWidthRatio: lyricsWidthRatio,
            HomeCoverHostColumnWidth:
                new LayoutLength(1, LayoutLengthUnit.Star),
            HomeLyricsHostColumnWidth:
                isCompact
                    ? new LayoutLength(0)
                    : new LayoutLength(lyricsWidthRatio, LayoutLengthUnit.Star),
            HomePlaylistHostColumnWidth:
                isPlaylistVisible
                    ? isCompact
                        ? new LayoutLength(1, LayoutLengthUnit.Star)
                        : new LayoutLength(playlistWidth)
                    : new LayoutLength(0),
            MainContentColumnSpan:
                isPlaylistVisible && isCompact
                    ? 1
                    : isPlaylistVisible
                        ? 2
                        : 3,
            MainContentMargin:
                isPlaylistVisible && !isCompact
                    ? new LayoutInsets(0, 0, 16, 0)
                    : new LayoutInsets(0),
            // In compact mode, use a 1:1 star ratio between the primary cover section and secondary lyrics panel.
            // This provides independent space for the cover art to remain centered regardless of track title length.
            NowPlayingPrimaryRowHeight:
                isCompact
                    ? new LayoutLength(1, LayoutLengthUnit.Star)
                    : new LayoutLength(1, LayoutLengthUnit.Star),
            NowPlayingSecondaryRowHeight:
                isCompact
                    ? new LayoutLength(1, LayoutLengthUnit.Star)
                    : new LayoutLength(0),
            NowPlayingCoverColumnWidth:
                new LayoutLength(1, LayoutLengthUnit.Star),
            NowPlayingLyricsColumnWidth:
                isCompact
                    ? new LayoutLength(0)
                    : new LayoutLength(lyricsWidthRatio, LayoutLengthUnit.Star),
            CoverRow: 0,
            CoverColumn: 0,
            CoverColumnSpan: isCompact ? 2 : 1,
            CoverMargin:
                isCompact
                    ? new LayoutInsets(12, 4, 12, 4)
                    : new LayoutInsets(20, 16, 20, 16),
            LyricsRow: isCompact ? 1 : 0,
            LyricsColumn: isCompact ? 0 : 1,
            LyricsColumnSpan: isCompact ? 2 : 1,
            // Small horizontal margin in compact: prevents the CornerRadius=16 border
            // from being clipped by PageSurfaceRoot's ClipToBounds=True at the page edge.
            LyricsMargin:
                isCompact
                    ? new LayoutInsets(0, 8, 0, 0)
                    : new LayoutInsets(0),
            LyricsPadding:
                isCompact
                    ? new LayoutInsets(16)
                    : new LayoutInsets(28),
            LyricsMinHeight:
                isCompact
                    ? 0
                    : 420);
    }

    #endregion
}

#endregion

#region Home Page Layout State

public sealed record HomePageLayoutState(
    bool IsCompact,
    bool IsPlaylistVisible,
    double LyricsWidthRatio,
    LayoutLength HomeCoverHostColumnWidth,
    LayoutLength HomeLyricsHostColumnWidth,
    LayoutLength HomePlaylistHostColumnWidth,
    int MainContentColumnSpan,
    LayoutInsets MainContentMargin,
    LayoutLength NowPlayingPrimaryRowHeight,
    LayoutLength NowPlayingSecondaryRowHeight,
    LayoutLength NowPlayingCoverColumnWidth,
    LayoutLength NowPlayingLyricsColumnWidth,
    int CoverRow,
    int CoverColumn,
    int CoverColumnSpan,
    LayoutInsets CoverMargin,
    int LyricsRow,
    int LyricsColumn,
    int LyricsColumnSpan,
    LayoutInsets LyricsMargin,
    LayoutInsets LyricsPadding,
    double LyricsMinHeight);

#endregion
