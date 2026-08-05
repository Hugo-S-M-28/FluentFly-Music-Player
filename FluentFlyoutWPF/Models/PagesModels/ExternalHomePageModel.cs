using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record ExternalHomePageModel(
    double CompactBreakpoint = 1080,
    double NarrowBreakpoint = 700,
    double ShortHeightBreakpoint = 680,
    double SessionListWidth = 296,
    double CompactSessionRowHeight = 176,
    double MaxContentWidth = 1560)
{
    public ExternalHomePageLayoutState CalculateLayout(double availableWidth, double availableHeight = 800)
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

        return new ExternalHomePageLayoutState(
            IsCompact: isCompact,
            IsNarrow: isNarrow,
            IsShort: isShort,
            SessionColumnWidth: sessionColumnWidth,
            SessionColumnDefinitionWidth: isCompact
                ? new LayoutLength(1, LayoutLengthUnit.Star)
                : new LayoutLength(sessionColumnWidth),
            DetailColumnWidth: isCompact
                ? new LayoutLength(0)
                : new LayoutLength(1, LayoutLengthUnit.Star),
            SessionRowHeight: sessionRowHeight,
            SessionRowDefinitionHeight: new LayoutLength(sessionRowHeight),
            PagePadding: pagePadding,
            PageMargin: new LayoutInsets(pagePadding),
            LayoutGap: gap,
            ArtworkSize: artworkSize,
            CardPadding: isNarrow ? 16 : isShort ? 18 : 24,
            CardPaddingThickness: new LayoutInsets(isNarrow ? 16 : isShort ? 18 : 24),
            HeaderIconSize: isNarrow ? 40 : 46,
            HeaderTitleSize: isNarrow ? 24 : 30,
            PlayerTitleSize: isNarrow ? 22 : availableWidth < 1280 ? 26 : 30,
            ContentHeight: contentHeight,
            MaxContentWidth: Math.Min(MaxContentWidth, innerWidth),
            SessionListRow: 0,
            SessionListColumn: 0,
            SessionListRowSpan: isCompact ? 1 : 2,
            SessionListMargin: isCompact
                ? new LayoutInsets(0, 0, 0, gap)
                : new LayoutInsets(0, 0, gap, 0),
            DetailRow: isCompact ? 1 : 0,
            DetailColumn: isCompact ? 0 : 1,
            DetailRowSpan: isCompact ? 1 : 2,
            DetailArtworkRowHeight: isNarrow ? new LayoutLength(1, LayoutLengthUnit.Auto) : new LayoutLength(1, LayoutLengthUnit.Star),
            DetailInfoRowHeight: isNarrow ? new LayoutLength(1, LayoutLengthUnit.Star) : new LayoutLength(0),
            DetailArtworkColumnWidth: isNarrow ? new LayoutLength(1, LayoutLengthUnit.Star) : new LayoutLength(1, LayoutLengthUnit.Auto),
            DetailInfoColumnWidth: isNarrow ? new LayoutLength(0) : new LayoutLength(1, LayoutLengthUnit.Star),
            DetailArtworkHorizontalAlignment: isNarrow ? LayoutHorizontalAlignment.Center : LayoutHorizontalAlignment.Left,
            PlaybackDetailsRow: isNarrow ? 1 : 0,
            PlaybackDetailsColumn: isNarrow ? 0 : 1,
            PlaybackDetailsMargin: isNarrow
                ? new LayoutInsets(0, gap, 0, 0)
                : new LayoutInsets(gap + 10, 0, 0, 0));
    }
}

public sealed record ExternalHomePageLayoutState(
    bool IsCompact,
    bool IsNarrow,
    bool IsShort,
    double SessionColumnWidth,
    LayoutLength SessionColumnDefinitionWidth,
    LayoutLength DetailColumnWidth,
    double SessionRowHeight,
    LayoutLength SessionRowDefinitionHeight,
    double PagePadding,
    LayoutInsets PageMargin,
    double LayoutGap,
    double ArtworkSize,
    double CardPadding,
    LayoutInsets CardPaddingThickness,
    double HeaderIconSize,
    double HeaderTitleSize,
    double PlayerTitleSize,
    double ContentHeight,
    double MaxContentWidth,
    int SessionListRow,
    int SessionListColumn,
    int SessionListRowSpan,
    LayoutInsets SessionListMargin,
    int DetailRow,
    int DetailColumn,
    int DetailRowSpan,
    LayoutLength DetailArtworkRowHeight,
    LayoutLength DetailInfoRowHeight,
    LayoutLength DetailArtworkColumnWidth,
    LayoutLength DetailInfoColumnWidth,
    LayoutHorizontalAlignment DetailArtworkHorizontalAlignment,
    int PlaybackDetailsRow,
    int PlaybackDetailsColumn,
    LayoutInsets PlaybackDetailsMargin);
