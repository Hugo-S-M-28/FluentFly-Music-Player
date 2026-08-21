using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FluentFlyoutWPF.Behaviors;

internal static class TaskbarHoverAnimator
{
    #region Static Fallback Brushes

    private static readonly SolidColorBrush FallbackBackground = CreateFrozenBrush(
        Color.FromArgb(197, 255, 255, 255),
        0.075);
    private static readonly SolidColorBrush FallbackBorder = CreateFrozenBrush(
        Color.FromArgb(93, 255, 255, 255),
        0.25);

    #endregion

    #region Animation Application Pipeline

    public static void Apply(
        Border backgroundTarget,
        Border borderTarget,
        bool isPointerOver,
        bool animated)
    {
        var targetBackground = Application.Current?.TryFindResource(
            "ControlFillColorSecondaryBrush") as SolidColorBrush ?? FallbackBackground;
        Brush targetBorder = Application.Current?.TryFindResource(
            "SurfaceStrokeColorDefaultBrush") as Brush ?? FallbackBorder;

        EnsureMutableBackground(backgroundTarget);
        var background = (SolidColorBrush)backgroundTarget.Background;
        Color targetColor = isPointerOver ? targetBackground.Color : Colors.Transparent;
        double targetOpacity = isPointerOver ? targetBackground.Opacity : 0;
        borderTarget.BorderBrush = isPointerOver ? targetBorder : Brushes.Transparent;

        background.BeginAnimation(SolidColorBrush.ColorProperty, null);
        background.BeginAnimation(SolidColorBrush.OpacityProperty, null);
        if (!animated)
        {
            background.Color = targetColor;
            background.Opacity = targetOpacity;
            return;
        }

        var easing = new CubicEase
        {
            EasingMode = isPointerOver ? EasingMode.EaseOut : EasingMode.EaseInOut
        };
        var duration = TimeSpan.FromMilliseconds(200);
        var colorAnim = new ColorAnimation(targetColor, duration) { EasingFunction = easing };
        var opacityAnim = new DoubleAnimation(targetOpacity, duration) { EasingFunction = easing };
        FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(colorAnim);
        FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(opacityAnim);
        background.BeginAnimation(SolidColorBrush.ColorProperty, colorAnim);
        background.BeginAnimation(SolidColorBrush.OpacityProperty, opacityAnim);
    }

    #endregion

    #region Brush Factory & Mutability Helpers

    private static void EnsureMutableBackground(Border target)
    {
        if (target.Background is SolidColorBrush brush && !brush.IsFrozen)
        {
            return;
        }

        var current = target.Background as SolidColorBrush;
        target.Background = new SolidColorBrush(current?.Color ?? Colors.Transparent)
        {
            Opacity = current?.Opacity ?? 0
        };
    }

    private static SolidColorBrush CreateFrozenBrush(Color color, double opacity)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    #endregion
}
