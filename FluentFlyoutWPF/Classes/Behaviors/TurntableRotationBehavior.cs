using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FluentFlyoutWPF.Classes.Behaviors;

public static class TurntableRotationBehavior
{
    public static readonly DependencyProperty EnableProperty =
        DependencyProperty.RegisterAttached(
            "Enable",
            typeof(bool),
            typeof(TurntableRotationBehavior),
            new PropertyMetadata(false, OnEnableChanged));

    public static bool GetEnable(DependencyObject obj) => (bool)obj.GetValue(EnableProperty);

    public static void SetEnable(DependencyObject obj, bool value) => obj.SetValue(EnableProperty, value);

    private static void OnEnableChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        if (dependencyObject is not FrameworkElement element)
        {
            return;
        }

        element.Loaded -= OnElementLoaded;
        element.Unloaded -= OnElementUnloaded;

        if ((bool)e.NewValue)
        {
            element.Loaded += OnElementLoaded;
            element.Unloaded += OnElementUnloaded;

            if (element.IsLoaded)
            {
                StartRotation(element);
            }
        }
        else
        {
            StopRotation(element);
        }
    }

    private static void OnElementLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && GetEnable(element))
        {
            StartRotation(element);
        }
    }

    private static void OnElementUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            StopRotation(element);
        }
    }

    private static void StartRotation(FrameworkElement element)
    {
        RotateTransform? rotation = element.RenderTransform as RotateTransform;
        if (element.RenderTransform is TransformGroup group)
        {
            foreach (Transform transform in group.Children)
            {
                if (transform is RotateTransform candidate)
                {
                    rotation = candidate;
                    break;
                }
            }
        }

        if (rotation == null)
        {
            rotation = new RotateTransform();
            element.RenderTransform = rotation;
        }

        rotation.BeginAnimation(
            RotateTransform.AngleProperty,
            new DoubleAnimation(0, 360, TimeSpan.FromSeconds(8))
            {
                RepeatBehavior = RepeatBehavior.Forever
            },
            HandoffBehavior.SnapshotAndReplace);
    }

    private static void StopRotation(FrameworkElement element)
    {
        if (element.RenderTransform is RotateTransform rotation)
        {
            rotation.BeginAnimation(RotateTransform.AngleProperty, null);
        }
        else if (element.RenderTransform is TransformGroup group)
        {
            foreach (Transform transform in group.Children)
            {
                if (transform is RotateTransform groupRotation)
                {
                    groupRotation.BeginAnimation(RotateTransform.AngleProperty, null);
                    break;
                }
            }
        }
    }
}
