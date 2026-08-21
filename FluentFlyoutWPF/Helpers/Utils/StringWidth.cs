using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace FluentFlyoutWPF.Helpers.Utils;

#region String Width Measurement Engine

public static class StringWidth
{
    #region Default Typeface & DPI Resolution

    private static readonly FontFamily DefaultFontFamily =
        new("Segoe UI");

    private static readonly Typeface DefaultTypeface =
        new(DefaultFontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private static readonly double DefaultPixelsPerDip =
        GetDefaultPixelsPerDip();

    private static double GetDefaultPixelsPerDip()
    {
        try
        {
            return VisualTreeHelper.GetDpi(new ContainerVisual()).PixelsPerDip;
        }
        catch
        {
            return 1.0;
        }
    }

    #endregion

    #region FormattedText Measurement Math

    public static double MeasureString(
        string candidate,
        double fontSize = 12,
        FontFamily? font = null)
    {
        if (string.IsNullOrEmpty(candidate))
        {
            return 0;
        }

        Typeface typeface =
            font is null || ReferenceEquals(font, DefaultFontFamily)
                ? DefaultTypeface
                : new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        var formattedText = new FormattedText(
            candidate,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize,
            Brushes.Black,
            DefaultPixelsPerDip);

        return formattedText.Width;
    }

    #endregion

    #region Measurement Overloads

    public static double GetStringWidth(
        string candidate) =>
        MeasureString(candidate, 12, DefaultFontFamily);

    public static double GetStringWidth(
        string candidate,
        double fontSize) =>
        MeasureString(candidate, fontSize, DefaultFontFamily);

    public static double GetStringWidth(
        string candidate,
        double unusedParam,
        double fontSize) =>
        MeasureString(candidate, fontSize, DefaultFontFamily);

    public static double GetStringWidth(
        string candidate,
        double fontSize,
        FontFamily font) =>
        MeasureString(candidate, fontSize, font);

    #endregion
}

#endregion
