namespace FluentFlyoutWPF.Models.ControlsModels;

public sealed class TaskbarWidgetControlModel
{
    private const double OuterHorizontalMargin = 8;
    private const double CoverWidth = 36;
    private const double CoverTextGap = 8;
    private const double TextControlsGap = 8;
    private const double ControlsWidth = 96;
    private const double MaxVisualWidth = 216;

    public string CachedTitleText { get; private set; } = string.Empty;
    public string CachedArtistText { get; private set; } = string.Empty;
    public double CachedTitleWidth { get; private set; }
    public double CachedArtistWidth { get; private set; }

    public void UpdateTextMetrics(
        string title,
        string artist,
        Func<string, double> measureText)
    {
        if (!string.Equals(CachedTitleText, title, StringComparison.Ordinal))
        {
            CachedTitleText = title;
            CachedTitleWidth = measureText(title);
        }

        if (!string.Equals(CachedArtistText, artist, StringComparison.Ordinal))
        {
            CachedArtistText = artist;
            CachedArtistWidth = measureText(artist);
        }
    }

    public TaskbarWidgetLayout CalculateLayout(bool controlsEnabled)
    {
        double textWidth = Math.Max(CachedTitleWidth, CachedArtistWidth);
        double reserved = OuterHorizontalMargin + CoverWidth + CoverTextGap +
                          (controlsEnabled ? ControlsWidth + TextControlsGap : 0);
        double visualWidth = Math.Min(textWidth + reserved, MaxVisualWidth);
        return new(visualWidth, 40, Math.Max(0, visualWidth - reserved));
    }

    public TaskbarWidgetControlsLayout CalculateControlsLayout(
        bool controlsEnabled,
        int controlsPosition)
    {
        bool controlsOnLeft = controlsPosition == 0;
        return new(
            ControlsColumn: controlsOnLeft ? 0 : 6,
            LeftControlsWidth: controlsEnabled && controlsOnLeft ? ControlsWidth : 0,
            LeftControlsGapWidth: controlsEnabled && controlsOnLeft ? TextControlsGap : 0,
            TextControlsGapWidth: controlsEnabled && !controlsOnLeft ? TextControlsGap : 0,
            RightControlsWidth: controlsEnabled && !controlsOnLeft ? ControlsWidth : 0);
    }

    public void ClearCachedTextMetrics()
    {
        CachedTitleText = string.Empty;
        CachedArtistText = string.Empty;
        CachedTitleWidth = 0;
        CachedArtistWidth = 0;
    }
}

public readonly record struct TaskbarWidgetLayout(
    double LogicalWidth,
    double LogicalHeight,
    double AvailableTextWidth);

public readonly record struct TaskbarWidgetControlsLayout(
    int ControlsColumn,
    double LeftControlsWidth,
    double LeftControlsGapWidth,
    double TextControlsGapWidth,
    double RightControlsWidth);
