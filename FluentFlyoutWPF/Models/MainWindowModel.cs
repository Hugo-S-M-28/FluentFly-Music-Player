namespace FluentFlyoutWPF.Models;

#region MainWindow Sizing & Layout State Model

public sealed record MainWindowModel(
    string WindowTitle = "FluentFlyout",
    double CompactBaseHeight = 64,
    double NormalBaseHeight = 112,
    double MaxExtraTitleHeightCompact = 18,
    double MaxExtraTitleHeightNormal = 36)
{
    #region Layout Calculations

    public double CalculateDesiredHeight(
        bool isCompact,
        int extraHeight,
        double actualTitleHeight,
        double singleLineTitleHeight = 18)
    {
        double additionalTitleHeight =
            Math.Max(
                0,
                actualTitleHeight - singleLineTitleHeight);

        if (isCompact)
        {
            return CompactBaseHeight +
                   extraHeight +
                   Math.Min(
                       MaxExtraTitleHeightCompact,
                       Math.Ceiling(additionalTitleHeight));
        }

        return NormalBaseHeight +
               extraHeight +
               Math.Min(
                   MaxExtraTitleHeightNormal,
                   Math.Ceiling(additionalTitleHeight));
    }

    public static int CalculateNormalBodyWidth(
        bool showRepeat,
        bool showShuffle,
        bool showPlayerInfo)
    {
        int controlsWidth = 126;

        if (showRepeat)
        {
            controlsWidth += 40;
        }

        if (showShuffle)
        {
            controlsWidth += 40;
        }

        if (showPlayerInfo)
        {
            controlsWidth += 72;
        }

        return Math.Max(
            248,
            Math.Max(180, controlsWidth));
    }

    public static double CalculateSeekTarget(
        double pointerX,
        double sliderWidth,
        double thumbWidth,
        double maximum)
    {
        if (!double.IsFinite(pointerX) ||
            !double.IsFinite(sliderWidth) ||
            !double.IsFinite(thumbWidth) ||
            !double.IsFinite(maximum) ||
            sliderWidth <= thumbWidth ||
            maximum <= 0)
        {
            return 0;
        }

        double ratio =
            (pointerX - (thumbWidth / 2)) /
            (sliderWidth - thumbWidth);

        return Math.Clamp(ratio, 0, 1) * maximum;
    }

    /// <summary>
    /// Calculates the full layout state in one pass.
    /// All values that change between compact and normal layouts are derived
    /// from <see cref="FlyoutLayoutOptions"/> so the view only has to consume
    /// strongly-typed properties (no DataTriggers required for the common
    /// properties).
    /// </summary>
    public MainWindowLayoutState CalculateLayoutState(
        bool isCompact,
        bool repeatEnabled,
        bool shuffleEnabled,
        bool playerInfoEnabled,
        bool centerTitleArtist,
        bool seekbarEnabled,
        bool mediaSessionSupportsSeekbar,
        bool isInternalPlayerActive,
        bool alwaysDisplay = false,
        double actualTitleHeight = 18)
    {
        FlyoutLayoutOptions options =
            FlyoutLayoutOptions.For(
                isCompact,
                repeatEnabled,
                shuffleEnabled,
                playerInfoEnabled);

        int compactWindowWidth =
            48 + 12 + 156 + 140 + 36;

        int compactBodyWidth =
            compactWindowWidth - 96;

        int normalBodyWidth =
            CalculateNormalBodyWidth(
                options.ShowRepeatButton,
                options.ShowShuffleButton,
                options.ShowPlayerName);

        int extraHeight =
            (seekbarEnabled && mediaSessionSupportsSeekbar) ||
            isInternalPlayerActive
                ? 36
                : 0;

        double windowHeight =
            CalculateDesiredHeight(
                isCompact,
                extraHeight,
                actualTitleHeight);

        bool isSeekbarVisible =
            (seekbarEnabled && mediaSessionSupportsSeekbar) ||
            isInternalPlayerActive;

        return new MainWindowLayoutState(
            isCompact,
            centerTitleArtist,
            isCompact
                ? compactWindowWidth
                : normalBodyWidth + 126,
            isCompact
                ? compactBodyWidth
                : normalBodyWidth,
            windowHeight,
            isCompact
                ? 152
                : Math.Max(160, normalBodyWidth - 12),
            extraHeight,
            isSeekbarVisible,
            alwaysDisplay,
            options);
    }

    #endregion
}

#endregion

#region MainWindow Layout State Snapshot

/// <summary>
/// Aggregated layout values for the media flyout main window. Includes the
/// historically-present window sizing fields plus presentation flags (margins,
/// grid placement) so the view can bind directly without DataTriggers.
/// </summary>
public sealed record MainWindowLayoutState(
    bool IsCompact,
    bool CenterTitleArtist,
    double WindowWidth,
    double BodyWidth,
    double WindowHeight,
    double SongInfoMaxWidth,
    int ExtraHeight,
    bool IsSeekbarVisible,
    bool AlwaysDisplay,
    FlyoutLayoutOptions Options)
{
    #region Visibility

    public bool IsPrimaryCloseVisible =>
        AlwaysDisplay && !IsCompact;

    public bool IsCompactCloseVisible =>
        AlwaysDisplay && IsCompact;

    #endregion

    #region Margins

    public System.Windows.Thickness OuterPanelMargin =>
        new(
            Options.OuterPanelMargin.Left,
            Options.OuterPanelMargin.Top,
            Options.OuterPanelMargin.Right,
            Options.OuterPanelMargin.Bottom);

    public System.Windows.Thickness BodyMargin =>
        new(
            Options.BodyMargin.Left,
            Options.BodyMargin.Top,
            Options.BodyMargin.Right,
            Options.BodyMargin.Bottom);

    public System.Windows.Thickness ControlsMargin =>
        new(
            Options.ControlsMargin.Left,
            Options.ControlsMargin.Top,
            Options.ControlsMargin.Right,
            Options.ControlsMargin.Bottom);

    #endregion

    #region Dimensions

    public double SongTitleMaxHeight =>
        Options.SongTitleMaxHeight;

    public double AlbumArtSize =>
        Options.AlbumArtSize;

    #endregion

    #region Grid Layout

    public int SongTitleColumnSpan =>
        Options.SongTitleColumnSpan;

    public int ControlsRow =>
        Options.ControlsRow;

    public int ControlsColumn =>
        Options.ControlsColumn;

    public int ControlsColumnSpan =>
        Options.ControlsColumnSpan;

    #endregion

    #region Alignment

    public System.Windows.VerticalAlignment ControlsVerticalAlignment =>
        Options.ControlsVerticalAlignment switch
        {
            LayoutVerticalAlignment.Top =>
                System.Windows.VerticalAlignment.Top,

            LayoutVerticalAlignment.Center =>
                System.Windows.VerticalAlignment.Center,

            LayoutVerticalAlignment.Bottom =>
                System.Windows.VerticalAlignment.Bottom,

            _ =>
                System.Windows.VerticalAlignment.Stretch
        };

    public System.Windows.HorizontalAlignment ControlsHorizontalAlignment =>
        Options.ControlsHorizontalAlignment switch
        {
            LayoutHorizontalAlignment.Left =>
                System.Windows.HorizontalAlignment.Left,

            LayoutHorizontalAlignment.Center =>
                System.Windows.HorizontalAlignment.Center,

            LayoutHorizontalAlignment.Right =>
                System.Windows.HorizontalAlignment.Right,

            _ =>
                System.Windows.HorizontalAlignment.Stretch
        };

    #endregion
}

#endregion

#region Flyout Layout Configuration Options

/// <summary>
/// Presentation-layer snapshot of every visual option that differs between
/// compact and normal layouts. Centralizing the values keeps view-side
/// DataTriggers small and lets the view model hand a fully-calculated set
/// of dimensions to the view.
/// </summary>
public sealed record FlyoutLayoutOptions
{
    #region Dimensions

    public double BaseHeight { get; init; }

    public double AlbumArtSize { get; init; }

    public double SongTitleMaxHeight { get; init; }

    #endregion

    #region Margins

    public LayoutInsets OuterPanelMargin { get; init; }

    public LayoutInsets BodyMargin { get; init; }

    public LayoutInsets ControlsMargin { get; init; }

    #endregion

    #region Grid Layout

    public int SongTitleColumnSpan { get; init; }

    public int ControlsRow { get; init; }

    public int ControlsColumn { get; init; }

    public int ControlsColumnSpan { get; init; }

    #endregion

    #region Alignment

    public LayoutVerticalAlignment ControlsVerticalAlignment { get; init; }

    public LayoutHorizontalAlignment ControlsHorizontalAlignment { get; init; }

    #endregion

    #region Visibility

    public bool ShowRepeatButton { get; init; }

    public bool ShowShuffleButton { get; init; }

    public bool ShowPlayerName { get; init; }

    #endregion

    #region Presets

    /// <summary>
    /// Normal (default) layout: large album art, controls in a second row
    /// below the title, all transport buttons available.
    /// </summary>
    public static FlyoutLayoutOptions Normal(
        bool repeatEnabled,
        bool shuffleEnabled,
        bool playerInfoEnabled) =>
        new()
        {
            BaseHeight = 112,

            OuterPanelMargin =
                new LayoutInsets(12),

            AlbumArtSize = 78,

            BodyMargin =
                new LayoutInsets(12, 0, 0, 0),

            SongTitleMaxHeight = 54,
            SongTitleColumnSpan = 2,

            ControlsRow = 1,
            ControlsColumn = 0,
            ControlsColumnSpan = 2,

            ControlsMargin =
                new LayoutInsets(0, 8, 0, 0),

            ControlsVerticalAlignment =
                LayoutVerticalAlignment.Top,

            ControlsHorizontalAlignment =
                LayoutHorizontalAlignment.Right,

            ShowRepeatButton = repeatEnabled,
            ShowShuffleButton = shuffleEnabled,
            ShowPlayerName = playerInfoEnabled
        };

    /// <summary>
    /// Compact layout: smaller album art, controls inline with the title,
    /// transport row trim (no repeat / shuffle / player name).
    /// </summary>
    public static FlyoutLayoutOptions Compact(
        bool repeatEnabled,
        bool shuffleEnabled,
        bool playerInfoEnabled) =>
        new()
        {
            BaseHeight = 64,

            OuterPanelMargin =
                new LayoutInsets(12, 4, 12, 4),

            AlbumArtSize = 48,

            BodyMargin =
                new LayoutInsets(12, 0, 0, 0),

            SongTitleMaxHeight = 36,
            SongTitleColumnSpan = 1,

            ControlsRow = 0,
            ControlsColumn = 1,
            ControlsColumnSpan = 1,

            ControlsMargin =
                new LayoutInsets(12, 0, 0, 0),

            ControlsVerticalAlignment =
                LayoutVerticalAlignment.Center,

            ControlsHorizontalAlignment =
                LayoutHorizontalAlignment.Stretch,

            ShowRepeatButton = false,
            ShowShuffleButton = false,
            ShowPlayerName = false
        };

    /// <summary>
    /// Selects the appropriate preset for the given mode flags.
    /// </summary>
    public static FlyoutLayoutOptions For(
        bool isCompact,
        bool repeatEnabled,
        bool shuffleEnabled,
        bool playerInfoEnabled) =>
        isCompact
            ? Compact(
                repeatEnabled,
                shuffleEnabled,
                playerInfoEnabled)
            : Normal(
                repeatEnabled,
                shuffleEnabled,
                playerInfoEnabled);

    #endregion
}

#endregion
