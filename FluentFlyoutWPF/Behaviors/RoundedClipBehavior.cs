using System.Windows;
using System.Windows.Media;

namespace FluentFlyoutWPF.Behaviors;

/// <summary>
/// Updates a frozen rounded clip only when size or radius changes.
/// </summary>
public static class RoundedClipBehavior
{
    #region Attached Dependency Properties & Accessors

    public static readonly DependencyProperty RadiusProperty =
        DependencyProperty.RegisterAttached(
            "Radius",
            typeof(double),
            typeof(RoundedClipBehavior),
            new PropertyMetadata(double.NaN, OnRadiusChanged));

    private static readonly DependencyProperty IsAttachedProperty =
        DependencyProperty.RegisterAttached(
            "IsAttached",
            typeof(bool),
            typeof(RoundedClipBehavior),
            new PropertyMetadata(false));

    public static void SetRadius(DependencyObject element, double value) =>
        element.SetValue(RadiusProperty, value);

    public static double GetRadius(DependencyObject element) =>
        (double)element.GetValue(RadiusProperty);

    #endregion

    #region Behavior Attachment & Size Change Events

    private static void OnRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        if (!(bool)element.GetValue(IsAttachedProperty))
        {
            element.SetValue(IsAttachedProperty, true);
            element.SizeChanged += OnSizeChanged;
        }

        UpdateClip(element);
    }

    private static void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            UpdateClip(element);
        }
    }

    #endregion

    #region Geometry Clip Generation

    private static void UpdateClip(FrameworkElement element)
    {
        double radius = GetRadius(element);
        double width = element.ActualWidth;
        double height = element.ActualHeight;
        if (!double.IsFinite(radius) || radius < 0 || width <= 0 || height <= 0)
        {
            element.Clip = null;
            return;
        }

        radius = Math.Min(radius, Math.Min(width, height) / 2.0);
        var geometry = new RectangleGeometry(new Rect(0, 0, width, height), radius, radius);
        geometry.Freeze();
        element.Clip = geometry;
    }

    #endregion
}
