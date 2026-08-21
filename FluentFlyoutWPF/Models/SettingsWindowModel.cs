namespace FluentFlyoutWPF.Models;

#region Settings Window Model

public sealed record SettingsWindowModel(
    string WindowTitle = "Settings",
    double DefaultWidth = 800,
    double DefaultHeight = 600,
    double MinimumWidth = 640,
    double MinimumHeight = 480)
{
    #region Window Sizing

    public SettingsWindowBounds CalculateInitialBounds(
        double requestedWidth,
        double requestedHeight,
        double workAreaWidth,
        double workAreaHeight)
    {
        double availableWidth =
            Math.Max(0, workAreaWidth - 32);

        double availableHeight =
            Math.Max(0, workAreaHeight - 32);

        double width =
            Math.Min(
                Math.Max(MinimumWidth, requestedWidth),
                availableWidth);

        double height =
            Math.Min(
                Math.Max(MinimumHeight, requestedHeight),
                availableHeight);

        return new SettingsWindowBounds(
            width,
            height,
            Math.Min(MinimumWidth, width),
            Math.Min(MinimumHeight, height));
    }

    #endregion

    #region Scroll & Viewport

    public static double CalculateScrollOffset(
        double currentOffset,
        int wheelDelta,
        double scrollableHeight)
    {
        double safeOffset =
            double.IsFinite(currentOffset)
                ? currentOffset
                : 0;

        double safeHeight =
            double.IsFinite(scrollableHeight)
                ? Math.Max(0, scrollableHeight)
                : 0;

        return Math.Clamp(
            safeOffset - wheelDelta,
            0,
            safeHeight);
    }

    public static double CalculateViewportHeight(
        double frameHeight,
        double chromeInset = 8,
        double minimumHeight = 120)
    {
        if (!double.IsFinite(frameHeight))
        {
            return Math.Max(0, minimumHeight);
        }

        double safeInset =
            double.IsFinite(chromeInset)
                ? Math.Max(0, chromeInset)
                : 0;

        double safeMinimum =
            double.IsFinite(minimumHeight)
                ? Math.Max(0, minimumHeight)
                : 0;

        return Math.Max(
            safeMinimum,
            frameHeight - safeInset);
    }

    #endregion

    #region Presentation

    public string FormatAcrylicToolTip(
        bool isSupported,
        string? failureMessage)
    {
        if (isSupported)
        {
            return string.Empty;
        }

        return failureMessage is { Length: > 0 } msg
            ? $"Acrylic no esta disponible; se usara Mica. Detalle: {msg}"
            : "Acrylic no esta disponible en esta version/configuracion de Windows; se usara Mica.";
    }

    #endregion
}

#endregion

#region Settings Window Bounds

public readonly record struct SettingsWindowBounds(
    double Width,
    double Height,
    double MinimumWidth,
    double MinimumHeight);

#endregion
