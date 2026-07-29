using System.Windows;

namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record ExternalHomePageModel(
    double CompactBreakpoint = 1080,
    double NarrowBreakpoint = 700,
    double ShortHeightBreakpoint = 680,
    double SessionListWidth = 296,
    double CompactSessionRowHeight = 176,
    double MaxContentWidth = 1560)
{
    public ExternalHomePageLayout CalculateLayout(double availableWidth, double availableHeight = 800)
    {
        availableWidth = double.IsFinite(availableWidth) ? Math.Max(0, availableWidth) : 0;
        availableHeight = double.IsFinite(availableHeight) ? Math.Max(0, availableHeight) : 0;

        bool isCompact = availableWidth < CompactBreakpoint;
        bool isNarrow = availableWidth < NarrowBreakpoint;
        bool isShort = availableHeight < ShortHeightBreakpoint;
        double pagePadding = isNarrow ? 16 : availableWidth < 1280 ? 24 : 32;
        double gap = isNarrow ? 12 : 18;
        double innerWidth = Math.Max(0, availableWidth - (pagePadding * 2));
        double artworkTarget = isNarrow
            ? Math.Max(0, innerWidth - 64)
            : Math.Min(availableWidth * 0.22, availableHeight * 0.36);
        double artworkMaximum = Math.Min(isNarrow ? 250 : 300, innerWidth);
        double artworkMinimum = Math.Min(isNarrow ? 168 : 180, artworkMaximum);
        double artworkSize = Math.Clamp(artworkTarget, artworkMinimum, artworkMaximum);
        double sessionColumnWidth = isCompact
            ? 0
            : Math.Clamp(availableWidth * 0.22, SessionListWidth, 340);
        double sessionRowHeight = isCompact
            ? isNarrow ? 160 : CompactSessionRowHeight
            : 0;
        double requestedContentHeight = isCompact
            ? sessionRowHeight + gap + (isNarrow ? artworkSize + 340 : Math.Max(340, artworkSize + 64))
            : Math.Clamp(availableHeight * 0.58, 360, 520);
        double availableContentHeight = Math.Max(320, availableHeight - (pagePadding * 2) - 92);
        double contentHeight = isCompact
            ? Math.Max(requestedContentHeight, availableContentHeight)
            : Math.Min(requestedContentHeight, availableContentHeight);

        return new ExternalHomePageLayout(
            IsCompact: isCompact,
            IsNarrow: isNarrow,
            IsShort: isShort,
            SessionColumnWidth: sessionColumnWidth,
            SessionColumnDefinitionWidth: isCompact
                ? new GridLength(1, GridUnitType.Star)
                : new GridLength(sessionColumnWidth),
            DetailColumnWidth: isCompact
                ? new GridLength(0)
                : new GridLength(1, GridUnitType.Star),
            SessionRowHeight: sessionRowHeight,
            SessionRowDefinitionHeight: new GridLength(sessionRowHeight),
            PagePadding: pagePadding,
            PageMargin: new Thickness(pagePadding),
            LayoutGap: gap,
            ArtworkSize: artworkSize,
            CardPadding: isNarrow ? 16 : isShort ? 18 : 24,
            CardPaddingThickness: new Thickness(isNarrow ? 16 : isShort ? 18 : 24),
            HeaderIconSize: isNarrow ? 40 : 46,
            HeaderTitleSize: isNarrow ? 24 : 30,
            PlayerTitleSize: isNarrow ? 22 : availableWidth < 1280 ? 26 : 30,
            ContentHeight: contentHeight,
            MaxContentWidth: Math.Min(MaxContentWidth, innerWidth),
            SessionListRow: 0,
            SessionListColumn: 0,
            SessionListRowSpan: isCompact ? 1 : 2,
            SessionListMargin: isCompact
                ? new Thickness(0, 0, 0, gap)
                : new Thickness(0, 0, gap, 0),
            DetailRow: isCompact ? 1 : 0,
            DetailColumn: isCompact ? 0 : 1,
            DetailRowSpan: isCompact ? 1 : 2,
            DetailArtworkRowHeight: isNarrow ? GridLength.Auto : new GridLength(1, GridUnitType.Star),
            DetailInfoRowHeight: isNarrow ? new GridLength(1, GridUnitType.Star) : new GridLength(0),
            DetailArtworkColumnWidth: isNarrow ? new GridLength(1, GridUnitType.Star) : GridLength.Auto,
            DetailInfoColumnWidth: isNarrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star),
            DetailArtworkHorizontalAlignment: isNarrow ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            PlaybackDetailsRow: isNarrow ? 1 : 0,
            PlaybackDetailsColumn: isNarrow ? 0 : 1,
            PlaybackDetailsMargin: isNarrow
                ? new Thickness(0, gap, 0, 0)
                : new Thickness(gap + 10, 0, 0, 0));
    }
}

public sealed record ExternalHomePageLayout(
    bool IsCompact,
    bool IsNarrow,
    bool IsShort,
    double SessionColumnWidth,
    GridLength SessionColumnDefinitionWidth,
    GridLength DetailColumnWidth,
    double SessionRowHeight,
    GridLength SessionRowDefinitionHeight,
    double PagePadding,
    Thickness PageMargin,
    double LayoutGap,
    double ArtworkSize,
    double CardPadding,
    Thickness CardPaddingThickness,
    double HeaderIconSize,
    double HeaderTitleSize,
    double PlayerTitleSize,
    double ContentHeight,
    double MaxContentWidth,
    int SessionListRow,
    int SessionListColumn,
    int SessionListRowSpan,
    Thickness SessionListMargin,
    int DetailRow,
    int DetailColumn,
    int DetailRowSpan,
    GridLength DetailArtworkRowHeight,
    GridLength DetailInfoRowHeight,
    GridLength DetailArtworkColumnWidth,
    GridLength DetailInfoColumnWidth,
    HorizontalAlignment DetailArtworkHorizontalAlignment,
    int PlaybackDetailsRow,
    int PlaybackDetailsColumn,
    Thickness PlaybackDetailsMargin);
