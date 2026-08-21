using System;

namespace FluentFlyoutWPF.Models.ControlsModels;

#region Taskbar Widget Control Model

public sealed class TaskbarWidgetControlModel
{
    #region Layout Constants

    public const double WidgetScale = 0.9;
    private const double OuterHorizontalMargin = 8;
    private const double CoverWidth = 36;
    private const double CoverTextGap = 8;
    private const double TextControlsGap = 8;
    private const double ControlsWidth = 96;
    private const double MaxVisualWidth = 216;

    #endregion

    #region Cached Metrics

    public string CachedTitleText { get; set; } = string.Empty;
    public string CachedArtistText { get; set; } = string.Empty;
    public double CachedTitleWidth { get; set; }
    public double CachedArtistWidth { get; set; }

    #endregion

    #region Layout Calculations

    public TaskbarWidgetLayout CalculateLayout(
        bool controlsEnabled)
    {
        double textWidth =
            Math.Max(
                CachedTitleWidth,
                CachedArtistWidth);

        double reserved =
            OuterHorizontalMargin +
            CoverWidth +
            CoverTextGap +
            (controlsEnabled ? ControlsWidth + TextControlsGap : 0);

        double visualWidth =
            Math.Min(
                textWidth + reserved,
                MaxVisualWidth);

        // Placement applies WidgetScale to both dimensions. Returning the
        // reciprocal height keeps the visible widget at the same 40 px height
        // as TaskbarVisualizerControl without an additional visual transform.
        return new TaskbarWidgetLayout(
            visualWidth / WidgetScale,
            40 / WidgetScale,
            Math.Max(0, visualWidth - reserved));
    }

    public TaskbarWidgetControlLayoutState CalculateControlLayout(
        bool controlsEnabled,
        int controlsPosition)
    {
        bool placeOnLeft = controlsPosition == 0;
        double controlsWidth = controlsEnabled ? ControlsWidth : 0;
        double controlsGap = controlsEnabled ? TextControlsGap : 0;

        return new TaskbarWidgetControlLayoutState(
            ControlsColumn: placeOnLeft ? 0 : 6,
            LeftControlsWidth: placeOnLeft ? controlsWidth : 0,
            LeftControlsGapWidth: placeOnLeft ? controlsGap : 0,
            RightControlsWidth: placeOnLeft ? 0 : controlsWidth,
            TextControlsGapWidth: placeOnLeft ? 0 : controlsGap);
    }

    #endregion
}

#endregion

#region Taskbar Widget Layout Results

public readonly record struct TaskbarWidgetLayout(
    double LogicalWidth,
    double LogicalHeight,
    double AvailableTextWidth);

public readonly record struct TaskbarWidgetControlLayoutState(
    int ControlsColumn,
    double LeftControlsWidth,
    double LeftControlsGapWidth,
    double RightControlsWidth,
    double TextControlsGapWidth);

#endregion
