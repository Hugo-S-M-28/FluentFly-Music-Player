namespace FluentFlyoutWPF.Models.WindowsModels;

#region Taskbar Layout Input & Plan Contracts

public readonly record struct TaskbarLayoutInput(
    int TaskbarWidth,
    int TaskbarHeight,
    double DpiScale,
    double WidgetLogicalWidth,
    double WidgetLogicalHeight,
    double VisualizerLogicalWidth,
    double VisualizerLogicalHeight,
    LayoutRect? NativeWidgetBounds,
    LayoutRect? TrayBounds);

public readonly record struct TaskbarLayoutOptions(
    bool WidgetEnabled,
    bool ApplyReservedAreaPadding,
    int ManualPadding,
    int WidgetPosition,
    bool VisualizerEnabled,
    int VisualizerPosition);

public readonly record struct TaskbarLayoutPlan(
    LayoutRect WidgetBounds,
    LayoutRect VisualizerBounds);

public readonly record struct TaskbarProgressState(
    double Ratio,
    bool IsVisible);

#endregion

#region Taskbar Positioning & Alignment Layout Engine

public sealed record TaskbarWindowModel(
    double VisualizerGap = 4,
    int DefaultEdgePadding = 20,
    int NativeWidgetsFallbackPadding = 216)
{
    public TaskbarLayoutPlan CalculateLayout(
        TaskbarLayoutInput input,
        TaskbarLayoutOptions options)
    {
        double dpiScale = double.IsFinite(input.DpiScale) && input.DpiScale > 0
            ? input.DpiScale
            : 1;
        int taskbarWidth = Math.Max(0, input.TaskbarWidth);
        int taskbarHeight = Math.Max(0, input.TaskbarHeight);
        int widgetWidth = ToPixels(input.WidgetLogicalWidth, dpiScale);
        int visualizerWidth = ToPixels(input.VisualizerLogicalWidth, dpiScale);
        int gap = ToPixels(VisualizerGap, dpiScale);
        int widgetTop = 0;

        int widgetLeft = options.WidgetPosition switch
        {
            1 => (taskbarWidth - widgetWidth) / 2,
            2 => taskbarWidth - widgetWidth - DefaultEdgePadding,
            _ => DefaultEdgePadding
        };

        if (options.WidgetPosition == 0)
        {
            if (options.VisualizerEnabled && options.VisualizerPosition == 0)
            {
                widgetLeft += visualizerWidth + gap;
            }

            if (options.ApplyReservedAreaPadding)
            {
                widgetLeft = input.NativeWidgetBounds is { } nativeWidget &&
                             nativeWidget.Right < taskbarWidth / 2d
                    ? (int)Math.Round(nativeWidget.Right) + 2
                    : widgetLeft + NativeWidgetsFallbackPadding + 2;
            }
        }
        else if (options.WidgetPosition == 1)
        {
            if (options.VisualizerEnabled)
            {
                int offset = (visualizerWidth + gap) / 2;
                widgetLeft += options.VisualizerPosition == 0 ? offset : -offset;
            }

            if (options.ApplyReservedAreaPadding)
            {
                widgetLeft = ApplyCenterPadding(
                    widgetLeft,
                    widgetTop,
                    widgetWidth,
                    taskbarHeight,
                    visualizerWidth,
                    gap,
                    taskbarWidth,
                    options.VisualizerEnabled,
                    options.VisualizerPosition,
                    input.NativeWidgetBounds,
                    input.TrayBounds);
            }
        }
        else
        {
            if (options.ApplyReservedAreaPadding &&
                input.NativeWidgetBounds is { } nativeWidget &&
                nativeWidget.Left > taskbarWidth / 2d)
            {
                widgetLeft = (int)Math.Round(nativeWidget.Left) - 1 - widgetWidth;
            }
            else if (input.TrayBounds is { } tray)
            {
                widgetLeft = (int)Math.Round(tray.Left) - widgetWidth - 1;
            }

            if (options.VisualizerEnabled && options.VisualizerPosition == 1)
            {
                widgetLeft -= visualizerWidth + gap;
            }
        }

        widgetLeft += (int)Math.Round(options.ManualPadding * dpiScale);
        LayoutRect widgetBounds = options.WidgetEnabled && widgetWidth > 0 && taskbarHeight > 0
            ? new LayoutRect(widgetLeft, widgetTop, widgetWidth, taskbarHeight)
            : LayoutRect.Empty;
        LayoutRect visualizerBounds = options.VisualizerEnabled && visualizerWidth > 0 && taskbarHeight > 0
            ? new LayoutRect(
                options.VisualizerPosition == 0
                    ? widgetLeft - visualizerWidth - gap
                    : widgetLeft + widgetWidth + gap,
                0,
                visualizerWidth,
                taskbarHeight)
            : LayoutRect.Empty;
        return new TaskbarLayoutPlan(widgetBounds, visualizerBounds);
    }

    private static int ToPixels(double logicalValue, double dpiScale) =>
        double.IsFinite(logicalValue) && logicalValue > 0
            ? (int)Math.Round(logicalValue * dpiScale)
            : 0;

    #endregion

    #region Center Offset & Reserved Area Collision Avoidance

    private static int ApplyCenterPadding(
        int widgetLeft,
        int widgetTop,
        int widgetWidth,
        int widgetHeight,
        int visualizerWidth,
        int gap,
        int taskbarWidth,
        bool visualizerEnabled,
        int visualizerPosition,
        LayoutRect? nativeWidgetBounds,
        LayoutRect? trayBounds)
    {
        LayoutRect group = GetGroupBounds(
            widgetLeft,
            widgetTop,
            widgetWidth,
            widgetHeight,
            visualizerWidth,
            gap,
            visualizerEnabled,
            visualizerPosition);
        LayoutRect? leftReserved =
            nativeWidgetBounds is { } leftWidget && leftWidget.Right < taskbarWidth / 2d
                ? leftWidget
                : null;
        LayoutRect? rightReserved = trayBounds ??
            (nativeWidgetBounds is { } rightWidget && rightWidget.Left > taskbarWidth / 2d
                ? rightWidget
                : null);

        if (leftReserved is { } left && OverlapsHorizontally(group, left))
        {
            widgetLeft += (int)Math.Ceiling(left.Right + 2 - group.Left);
            group = GetGroupBounds(widgetLeft, widgetTop, widgetWidth, widgetHeight,
                visualizerWidth, gap, visualizerEnabled, visualizerPosition);
        }

        if (rightReserved is { } right && OverlapsHorizontally(group, right))
        {
            widgetLeft -= (int)Math.Ceiling(group.Right - (right.Left - 1));
            group = GetGroupBounds(widgetLeft, widgetTop, widgetWidth, widgetHeight,
                visualizerWidth, gap, visualizerEnabled, visualizerPosition);
        }

        if (group.Left < 0)
        {
            widgetLeft += (int)Math.Ceiling(-group.Left);
            group = GetGroupBounds(widgetLeft, widgetTop, widgetWidth, widgetHeight,
                visualizerWidth, gap, visualizerEnabled, visualizerPosition);
        }

        if (group.Right > taskbarWidth)
        {
            widgetLeft -= (int)Math.Ceiling(group.Right - taskbarWidth);
        }

        return widgetLeft;
    }

    private static LayoutRect GetGroupBounds(
        int widgetLeft,
        int widgetTop,
        int widgetWidth,
        int widgetHeight,
        int visualizerWidth,
        int gap,
        bool visualizerEnabled,
        int visualizerPosition)
    {
        double left = widgetLeft;
        double right = widgetLeft + widgetWidth;
        if (visualizerEnabled)
        {
            if (visualizerPosition == 0)
            {
                left -= visualizerWidth + gap;
            }
            else
            {
                right += visualizerWidth + gap;
            }
        }

        return new LayoutRect(left, widgetTop, Math.Max(0, right - left), widgetHeight);
    }

    private static bool OverlapsHorizontally(LayoutRect first, LayoutRect second) =>
        first.Left < second.Right && first.Right > second.Left;

    #endregion

    #region Progress Calculation Engine

    public static TaskbarProgressState CalculateProgress(double currentSeconds, double totalSeconds)
    {
        currentSeconds = Math.Max(0, currentSeconds);
        totalSeconds = Math.Max(0, totalSeconds);

        if (totalSeconds <= 0 || currentSeconds <= 0)
        {
            return new TaskbarProgressState(0.0, false);
        }

        return new TaskbarProgressState(Math.Clamp(currentSeconds / totalSeconds, 0, 1), true);
    }

    #endregion
}
