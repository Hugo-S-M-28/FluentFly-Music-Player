using System;
using System.Globalization;

namespace FluentFlyoutWPF.Models.ControlsModels;

#region Color Primitives & Layout Results

public readonly record struct RgbaColor(
    byte R,
    byte G,
    byte B,
    byte A = byte.MaxValue);

public readonly record struct ColorPickerThumbLayout(
    LayoutInsets SaturationValue,
    LayoutInsets Hue,
    LayoutInsets Alpha);

#endregion

#region Color Picker Control Model

public sealed record ColorPickerControlModel(
    byte R = 128,
    byte G = 128,
    byte B = 128,
    byte A = 255)
{
    #region Hex Conversion & Parsing

    public string ToHex() =>
        ToHex(new RgbaColor(R, G, B, A));

    public static string ToHex(RgbaColor color)
    {
        return color.A == byte.MaxValue
            ? $"#{color.R:X2}{color.G:X2}{color.B:X2}"
            : $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    public static bool TryParseHex(
        string? value,
        out RgbaColor color)
    {
        color = default;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string hex = value.Trim().TrimStart('#');

        if (hex.Length is not (6 or 8) ||
            !uint.TryParse(
                hex,
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out uint parsed))
        {
            return false;
        }

        color = hex.Length == 6
            ? new RgbaColor(
                (byte)(parsed >> 16),
                (byte)(parsed >> 8),
                (byte)parsed)
            : new RgbaColor(
                (byte)(parsed >> 16),
                (byte)(parsed >> 8),
                (byte)parsed,
                (byte)(parsed >> 24));

        return true;
    }

    #endregion

    #region Color Space Conversions (RGB / HSV)

    public static (double Hue, double Saturation, double Value) RgbToHsv(
        byte r,
        byte g,
        byte b)
    {
        double rd = r / 255.0;
        double gd = g / 255.0;
        double bd = b / 255.0;

        double max = Math.Max(rd, Math.Max(gd, bd));
        double min = Math.Min(rd, Math.Min(gd, bd));
        double delta = max - min;

        double hue = 0;

        if (delta > 1e-5)
        {
            if (Math.Abs(max - rd) < 1e-5)
            {
                hue = 60 * (((gd - bd) / delta) % 6);
            }
            else if (Math.Abs(max - gd) < 1e-5)
            {
                hue = 60 * (((bd - rd) / delta) + 2);
            }
            else
            {
                hue = 60 * (((rd - gd) / delta) + 4);
            }
        }

        if (hue < 0)
        {
            hue += 360;
        }

        double saturation = Math.Abs(max) < 1e-5 ? 0 : delta / max;
        double val = max;

        return (hue, saturation, val);
    }

    public static (byte R, byte G, byte B, byte A) HsvToRgba(
        double hue,
        double saturation,
        double value,
        byte alpha = 255)
    {
        hue = NormalizeHue(hue);
        saturation = ClampUnit(saturation);
        value = ClampUnit(value);

        double c = value * saturation;
        double x = c * (1 - Math.Abs((hue / 60) % 2 - 1));
        double m = value - c;

        double r = 0, g = 0, b = 0;

        if (hue is >= 0 and < 60)
        {
            r = c; g = x; b = 0;
        }
        else if (hue is >= 60 and < 120)
        {
            r = x; g = c; b = 0;
        }
        else if (hue is >= 120 and < 180)
        {
            r = 0; g = c; b = x;
        }
        else if (hue is >= 180 and < 240)
        {
            r = 0; g = x; b = c;
        }
        else if (hue is >= 240 and < 300)
        {
            r = x; g = 0; b = c;
        }
        else if (hue is >= 300 and <= 360)
        {
            r = c; g = 0; b = x;
        }

        byte red = (byte)Math.Round(Math.Clamp((r + m) * 255, 0, 255));
        byte green = (byte)Math.Round(Math.Clamp((g + m) * 255, 0, 255));
        byte blue = (byte)Math.Round(Math.Clamp((b + m) * 255, 0, 255));

        return (red, green, blue, alpha);
    }

    #endregion

    #region Normalization & Value Clamping

    public static double ClampUnit(double value) =>
        double.IsFinite(value)
            ? Math.Clamp(value, 0, 1)
            : 0;

    public static double ClampAlpha(double value) =>
        double.IsFinite(value)
            ? Math.Clamp(value, 0, byte.MaxValue)
            : 0;

    public static double ClampHue(double value) =>
        double.IsFinite(value)
            ? Math.Clamp(value, 0, 360)
            : 0;

    public static double NormalizeHue(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0;
        }

        double normalized = value % 360;
        return normalized < 0 ? normalized + 360 : normalized;
    }

    public static (double Saturation, double Value) FromNormalizedSaturationValue(
        double normalizedX,
        double normalizedY) =>
        (ClampUnit(normalizedX), 1 - ClampUnit(normalizedY));

    public static double HueFromNormalizedTop(double normalizedFromTop) =>
        (1 - ClampUnit(normalizedFromTop)) * 360;

    public static double AlphaFromNormalizedTop(double normalizedFromTop) =>
        (1 - ClampUnit(normalizedFromTop)) * byte.MaxValue;

    #endregion

    #region Layout Math & Thumb Positioning

    public static ColorPickerThumbLayout CalculateThumbLayout(
        double hue,
        double saturation,
        double value,
        double alpha,
        double saturationValueWidth,
        double saturationValueHeight,
        double hueHeight,
        double alphaHeight)
    {
        double width = NormalizeExtent(saturationValueWidth);
        double height = NormalizeExtent(saturationValueHeight);
        double safeHueHeight = NormalizeExtent(hueHeight);
        double safeAlphaHeight = NormalizeExtent(alphaHeight);

        return new ColorPickerThumbLayout(
            new LayoutInsets(
                (ClampUnit(saturation) * width) - 8,
                ((1 - ClampUnit(value)) * height) - 8,
                0,
                0),
            new LayoutInsets(
                0,
                ((1 - (ClampHue(hue) / 360d)) * safeHueHeight) - 4,
                0,
                0),
            new LayoutInsets(
                0,
                ((1 - (ClampAlpha(alpha) / byte.MaxValue)) * safeAlphaHeight) - 4,
                0,
                0));
    }

    private static double NormalizeExtent(double value) =>
        double.IsFinite(value) ? Math.Max(0, value) : 0;

    #endregion
}

#endregion
