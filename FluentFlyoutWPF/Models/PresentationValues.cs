using System;

namespace FluentFlyoutWPF.Models;

#region Layout Flow & Alignments

public enum LayoutFlowDirection
{
    LeftToRight,
    RightToLeft
}

public enum LayoutLengthUnit
{
    Pixel,
    Star,
    Auto
}

public enum LayoutHorizontalAlignment
{
    Left,
    Center,
    Right,
    Stretch
}

public enum LayoutVerticalAlignment
{
    Top,
    Center,
    Bottom,
    Stretch
}

#endregion

#region Layout Values & Insets

public readonly record struct LayoutLength(
    double Value,
    LayoutLengthUnit Unit = LayoutLengthUnit.Pixel);

public readonly record struct LayoutInsets(
    double Left,
    double Top,
    double Right,
    double Bottom)
{
    public LayoutInsets(double uniform)
        : this(uniform, uniform, uniform, uniform)
    {
    }
}

#endregion

#region Layout Rectangles

public readonly record struct LayoutRect(
    double Left,
    double Top,
    double Width,
    double Height)
{
    public static LayoutRect Empty => default;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public double Right => Left + Width;

    public double Bottom => Top + Height;

    public LayoutRect Union(LayoutRect other)
    {
        if (IsEmpty) return other;
        if (other.IsEmpty) return this;

        double left = Math.Min(Left, other.Left);
        double top = Math.Min(Top, other.Top);
        double right = Math.Max(Right, other.Right);
        double bottom = Math.Max(Bottom, other.Bottom);

        return new LayoutRect(left, top, right - left, bottom - top);
    }
}

#endregion
