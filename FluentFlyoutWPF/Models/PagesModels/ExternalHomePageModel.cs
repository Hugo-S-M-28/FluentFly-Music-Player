using FluentFlyoutWPF.Models;
using System;

namespace FluentFlyoutWPF.Models.PagesModels;

#region External Home Page Model

public sealed record ExternalHomePageModel(
    double CompactBreakpoint = 1080,
    double NarrowBreakpoint = 700,
    double ShortHeightBreakpoint = 680,
    double CompactSessionRowHeight = 186,
    double MaxContentWidth = 1800)
{
    #region Layout Calculations

    public ExternalHomePageLayoutState CalculateLayout(
        double availableWidth,
        double availableHeight = 800)
    {
        availableWidth =
            double.IsFinite(availableWidth)
                ? Math.Max(0, availableWidth)
                : 0;

        availableHeight =
            double.IsFinite(availableHeight)
                ? Math.Max(0, availableHeight)
                : 0;

        bool isCompact =
            availableWidth < CompactBreakpoint;

        bool isNarrow =
            availableWidth < NarrowBreakpoint;

        bool isShort =
            availableHeight < ShortHeightBreakpoint;

        double pagePadding =
            isNarrow
                ? 16
                : availableWidth < 1280
                    ? 24
                    : availableWidth < 1600
                        ? 32
                        : 40;

        double gap =
            isNarrow
                ? 12
                : availableWidth < 1600
                    ? 18
                    : 24;

        double innerWidth =
            Math.Max(0, availableWidth - (pagePadding * 2));

        double artworkSize =
            CalculateArtworkSize(
                availableWidth,
                availableHeight,
                innerWidth,
                isNarrow,
                isShort);

        double sessionColumnWidth =
            isCompact
                ? 0
                : Math.Clamp(availableWidth * 0.28, 340, 560);

        double sessionRowHeight =
            isCompact
                ? (isNarrow ? CompactSessionRowHeight : CompactSessionRowHeight + 30)
                : 0;

        double contentHeight =
            CalculateContentHeight(
                availableHeight,
                isCompact,
                isNarrow,
                sessionRowHeight,
                gap,
                artworkSize,
                pagePadding);

        double cardPadding =
            isCompact
                ? (isNarrow ? 14 : 16)
                : (isNarrow ? 16 : isShort ? 18 : availableWidth >= 1600 ? 26 : 22);

        double effectiveMaxWidth =
            availableWidth >= 1600
                ? Math.Min(2200, innerWidth)
                : Math.Min(MaxContentWidth, innerWidth);

        return new ExternalHomePageLayoutState(
            IsCompact: isCompact,
            IsNarrow: isNarrow,
            IsShort: isShort,
            SessionColumnWidth: sessionColumnWidth,
            SessionColumnDefinitionWidth:
                isCompact
                    ? new LayoutLength(1, LayoutLengthUnit.Star)
                    : new LayoutLength(sessionColumnWidth),
            DetailColumnWidth:
                isCompact
                    ? new LayoutLength(0)
                    : new LayoutLength(1, LayoutLengthUnit.Star),
            SessionRowHeight: sessionRowHeight,
            SessionRowDefinitionHeight:
                new LayoutLength(sessionRowHeight),
            PagePadding: pagePadding,
            PageMargin: new LayoutInsets(pagePadding),
            ArtworkSize: artworkSize,
            CardPaddingThickness: new LayoutInsets(cardPadding),
            HeaderIconSize: isNarrow ? 40 : availableWidth < 1600 ? 46 : 52,
            HeaderTitleSize: isNarrow ? 24 : availableWidth < 1600 ? 30 : 34,
            PlayerTitleSize: isNarrow ? 22 : availableWidth < 1280 ? 26 : availableWidth < 1600 ? 30 : 34,
            ContentHeight: contentHeight,
            MaxContentWidth: effectiveMaxWidth,
            SessionListRow: 0,
            SessionListColumn: 0,
            SessionListRowSpan: isCompact ? 1 : 2,
            SessionListMargin:
                isCompact
                    ? new LayoutInsets(0, 0, 0, gap)
                    : new LayoutInsets(0, 0, gap, 0),
            DetailRow: isCompact ? 1 : 0,
            DetailColumn: isCompact ? 0 : 1,
            DetailRowSpan: isCompact ? 1 : 2,
            DetailArtworkRowHeight:
                isNarrow
                    ? new LayoutLength(1, LayoutLengthUnit.Auto)
                    : new LayoutLength(1, LayoutLengthUnit.Star),
            DetailInfoRowHeight:
                isNarrow
                    ? new LayoutLength(1, LayoutLengthUnit.Star)
                    : new LayoutLength(0),
            DetailArtworkColumnWidth:
                isNarrow
                    ? new LayoutLength(1, LayoutLengthUnit.Star)
                    : new LayoutLength(1, LayoutLengthUnit.Auto),
            DetailInfoColumnWidth:
                isNarrow
                    ? new LayoutLength(0)
                    : new LayoutLength(1, LayoutLengthUnit.Star),
            DetailArtworkHorizontalAlignment:
                isNarrow
                    ? LayoutHorizontalAlignment.Center
                    : LayoutHorizontalAlignment.Left,
            PlaybackDetailsRow: isNarrow ? 1 : 0,
            PlaybackDetailsColumn: isNarrow ? 0 : 1,
            PlaybackDetailsMargin:
                isNarrow
                    ? new LayoutInsets(0, gap, 0, 0)
                    : new LayoutInsets(gap + 10, 0, 0, 0));
    }

    #endregion

    #region Artwork & Content Sizing Helpers

    private static double CalculateArtworkSize(
        double width,
        double height,
        double innerWidth,
        bool isNarrow,
        bool isShort)
    {
        double artworkTarget =
            isNarrow
                ? Math.Max(0, innerWidth - 64)
                : Math.Min(width * 0.30, height * 0.48);

        double artworkMaximum =
            Math.Min(
                isNarrow
                    ? (isShort ? 180 : 250)
                    : (isShort ? 240 : height >= 900 ? 440 : 360),
                innerWidth);

        double artworkMinimum =
            Math.Min(
                isNarrow
                    ? (isShort ? 120 : 168)
                    : (isShort ? 140 : 180),
                artworkMaximum);

        return Math.Clamp(artworkTarget, artworkMinimum, artworkMaximum);
    }

    private static double CalculateContentHeight(
        double height,
        bool isCompact,
        bool isNarrow,
        double sessionRowHeight,
        double gap,
        double artworkSize,
        double pagePadding)
    {
        if (isCompact)
        {
            double requestedContentHeight =
                sessionRowHeight +
                gap +
                (isNarrow
                    ? artworkSize + 340
                    : Math.Max(340, artworkSize + 64));

            double availableContentHeight =
                Math.Max(400, height - (pagePadding * 2) - 80);

            return Math.Max(requestedContentHeight, availableContentHeight);
        }

        // On large screens (!isCompact), do not extend vertically based on window height.
        // Keep content height bounded to the horizontal card height requirement.
        return Math.Clamp(artworkSize + 140, 440, 540);
    }

    #endregion
}

#endregion

#region External Home Page Layout State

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
    double ArtworkSize,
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

#endregion
