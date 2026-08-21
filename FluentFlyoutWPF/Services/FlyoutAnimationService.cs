using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Contracts;
using MicaWPF.Controls;
using NLog;
using System;
using System.Windows;
using System.Windows.Media.Animation;
using static FluentFlyoutWPF.Helpers.Utils.MonitorUtil;

namespace FluentFlyoutWPF.Services;

public sealed class FlyoutAnimationService : IFlyoutAnimationService
{
    #region Animation Timing & Easing Curves Configuration

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly ISettingsService _settingsService;

    public FlyoutAnimationService(ISettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    public int GetDuration()
    {
        int msDuration = _settingsService.Current.FlyoutAnimationSpeed switch
        {
            0 => 0, // off
            1 => 150, // 0.5x
            2 => 300, // 1x
            3 => 450, // 1.5x
            4 => 600, // 2x
            _ => 900 // 3x
        };
        return msDuration;
    }

    private EasingFunctionBase? GetEasingStyle(bool easeOut)
    {
        EasingMode easingMode = easeOut ? EasingMode.EaseOut : EasingMode.EaseIn;
        EasingFunctionBase? easingStyle = _settingsService.Current.FlyoutAnimationEasingStyle switch
        {
            1 => new SineEase { EasingMode = easingMode }, // sine
            2 => new QuadraticEase { EasingMode = easingMode }, // quadratic
            3 => new CubicEase { EasingMode = easingMode }, // cubic
            _ => null
        };
        return easingStyle;
    }

    private MonitorInfo GetSelectedMonitor()
    {
        return MonitorUtil.GetSelectedMonitor(_settingsService.Current.FlyoutSelectedMonitor);
    }

    #endregion

    #region Storyboard Inspection & Extraction Helpers

    private static bool TryGetStoryboardAnimations(
        Storyboard storyboard,
        out DoubleAnimation? moveAnimation,
        out DoubleAnimation? opacityAnimation,
        out DoubleAnimation? scaleXAnimation,
        out DoubleAnimation? scaleYAnimation)
    {
        moveAnimation = null;
        opacityAnimation = null;
        scaleXAnimation = null;
        scaleYAnimation = null;

        if (storyboard == null || storyboard.Children.Count < 2)
        {
            return false;
        }

        moveAnimation = storyboard.Children[0] as DoubleAnimation;
        opacityAnimation = storyboard.Children[1] as DoubleAnimation;

        if (moveAnimation == null || opacityAnimation == null)
        {
            return false;
        }

        if (storyboard.Children.Count >= 4)
        {
            scaleXAnimation = storyboard.Children[2] as DoubleAnimation;
            scaleYAnimation = storyboard.Children[3] as DoubleAnimation;
        }

        return true;
    }

    #endregion

    #region Multi-Monitor Geometry & Window Placement Math

    /// <summary>
    /// Computes the flyout window placement coordinates (in physical screen pixels).
    /// This method is a pure calculation: it does NOT move or modify the window in any way.
    /// Callers are responsible for providing accurate physical pixel dimensions of the window
    /// by measuring the window on the correct target monitor before calling this method.
    /// </summary>
    /// <param name="alwaysBottom">If true, forces the flyout to appear at the bottom-center regardless of Position setting.</param>
    /// <param name="monitor">The target monitor where the flyout will be displayed.</param>
    /// <param name="physicalWindowWidth">Physical pixel width of the window (measured on the target monitor).</param>
    /// <param name="physicalWindowHeight">Physical pixel height of the window (measured on the target monitor).</param>
    /// <param name="windowLeft">Output: the physical X coordinate for the flyout's final position.</param>
    /// <param name="fromTop">Output: the physical Y coordinate for the animation's start position (offset/off-screen side).</param>
    /// <param name="toTop">Output: the physical Y coordinate for the animation's end position (visible position).</param>
    private void ComputeFlyoutPlacement(
        bool alwaysBottom,
        MonitorInfo monitor,
        double physicalWindowWidth,
        double physicalWindowHeight,
        out double windowLeft,
        out double fromTop,
        out double toTop)
    {
        var workArea = monitor.workArea;

        windowLeft = 0;
        toTop = 0;
        int position = _settingsService.Current.Position;

        if (alwaysBottom == false)
        {
            if (position == 0)
            {
                windowLeft = workArea.Left + 16;
                toTop = workArea.Top + workArea.Height - physicalWindowHeight - 16;
            }
            else if (position == 1)
            {
                windowLeft = workArea.Left + workArea.Width / 2 - physicalWindowWidth / 2;
                toTop = workArea.Top + workArea.Height - physicalWindowHeight - 80;
            }
            else if (position == 2)
            {
                windowLeft = workArea.Left + workArea.Width - physicalWindowWidth - 16;
                toTop = workArea.Top + workArea.Height - physicalWindowHeight - 16;
            }
            else if (position == 3)
            {
                windowLeft = workArea.Left + 16;
                toTop = workArea.Top + 16;
            }
            else if (position == 4)
            {
                windowLeft = workArea.Left + workArea.Width / 2 - physicalWindowWidth / 2;
                toTop = workArea.Top + 16;
            }
            else if (position == 5)
            {
                windowLeft = workArea.Left + workArea.Width - physicalWindowWidth - 16;
                toTop = workArea.Top + 16;
            }
        }
        else
        {
            windowLeft = workArea.Left + workArea.Width / 2 - physicalWindowWidth / 2;
            toTop = workArea.Top + workArea.Height - physicalWindowHeight - 16;
        }

        if (_settingsService.Current.FlyoutAnimationSpeed == 0)
        {
            fromTop = toTop;
        }
        else
        {
            if (alwaysBottom == false && (position == 3 || position == 4 || position == 5))
            {
                fromTop = toTop - 26;
            }
            else if (alwaysBottom == false && position == 1)
            {
                fromTop = toTop + 10;
            }
            else
            {
                fromTop = toTop + 26;
            }
        }
    }

    /// <summary>
    /// Moves the window to an off-screen position on the target monitor so that Win32 can
    /// resolve the correct per-monitor DPI, then measures the window's physical pixel size.
    /// The window is moved far above the work area so it is never visible on screen.
    /// </summary>
    private static Rect MeasureWindowOnMonitor(MicaWindow window, MonitorInfo monitor)
    {
        var workArea = monitor.workArea;
        // Place the window horizontally within the target monitor but far above its top edge
        // so it is not visible while we measure its DPI-aware physical size.
        WindowHelper.SetPosition(window, workArea.Left, workArea.Top - 30000);
        return WindowHelper.GetPlacement(window);
    }

    private void ApplyImmediatePlacement(MicaWindow window, bool alwaysBottom = false, MonitorInfo? selectedMonitor = null)
    {
        try
        {
            var monitor = selectedMonitor != null ? selectedMonitor.Value : GetSelectedMonitor();

            // Measure physical size on the correct monitor without a visible flash.
            var windowRect = MeasureWindowOnMonitor(window, monitor);

            ComputeFlyoutPlacement(
                alwaysBottom,
                monitor,
                windowRect.Width,
                windowRect.Height,
                out double windowLeft,
                out _,
                out double toTop);

            double dpiScale = monitor.dpiY > 0 ? monitor.dpiY : 96.0;
            double targetLeft = windowLeft * 96.0 / dpiScale;
            double targetTop = toTop * 96.0 / dpiScale;

            WindowHelper.SetPosition(window, windowLeft, toTop);
            window.Left = targetLeft;
            window.Top = targetTop;
            window.Opacity = 1.0;

            WindowHelper.SetVisibility(window, true);
            WindowHelper.SetTopmost(window);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "FlyoutAnimationService: Failed to apply immediate placement fallback.");
        }
    }

    #endregion

    #region Window Open Transition Orchestration

    public void Open(MicaWindow window, bool alwaysBottom = false, MonitorInfo? selectedMonitor = null)
    {
        var eventTriggers = window.Triggers.Count > 0 ? window.Triggers[0] as EventTrigger : null;
        var beginStoryboard = eventTriggers?.Actions.Count > 0 ? eventTriggers.Actions[0] as BeginStoryboard : null;
        if (beginStoryboard == null)
        {
            Logger.Error("FlyoutAnimationService: Failed to find BeginStoryboard in window triggers. Check XAML structure.");
            ApplyImmediatePlacement(window, alwaysBottom, selectedMonitor);
            return;
        }
        var storyboard = beginStoryboard.Storyboard;

        if (!TryGetStoryboardAnimations(storyboard, out var moveAnimation, out var opacityAnimation, out var scaleXAnimation, out var scaleYAnimation))
        {
            Logger.Error("FlyoutAnimationService: Storyboard missing children (need at least 2: Top, Opacity).");
            ApplyImmediatePlacement(window, alwaysBottom, selectedMonitor);
            return;
        }

        var monitor = selectedMonitor != null ? selectedMonitor.Value : GetSelectedMonitor();

        // Measure the window's physical size on the target monitor off-screen.
        // This ensures DPI-aware dimensions without ever showing the window at a visible position.
        var windowRect = MeasureWindowOnMonitor(window, monitor);

        ComputeFlyoutPlacement(
            alwaysBottom,
            monitor,
            windowRect.Width,
            windowRect.Height,
            out double windowLeft,
            out double fromTop,
            out double toTop);

        // Move to the animation start position (still off-screen or at the slide-in offset).
        WindowHelper.SetPosition(window, windowLeft, fromTop);

        double dpiScale = monitor.dpiY > 0 ? monitor.dpiY : 96.0;
        window.Left = windowLeft * 96.0 / dpiScale;
        moveAnimation!.From = fromTop * 96.0 / dpiScale;
        moveAnimation!.To = toTop * 96.0 / dpiScale;

        int msDuration = GetDuration();
        var easing = GetEasingStyle(true);

        opacityAnimation!.From = _settingsService.Current.FlyoutAnimationSpeed == 0 ? 1 : 0;
        opacityAnimation!.To = 1;
        opacityAnimation!.Duration = new Duration(TimeSpan.FromMilliseconds(msDuration));
        opacityAnimation!.EasingFunction = easing;

        moveAnimation!.Duration = new Duration(TimeSpan.FromMilliseconds(msDuration));
        moveAnimation!.EasingFunction = easing;

        if (scaleXAnimation != null && scaleYAnimation != null)
        {
            scaleXAnimation.From = _settingsService.Current.FlyoutAnimationSpeed == 0 ? 1 : 0.95;
            scaleXAnimation.To = 1.0;
            scaleXAnimation.Duration = new Duration(TimeSpan.FromMilliseconds(msDuration));
            scaleXAnimation.EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut };

            scaleYAnimation.From = _settingsService.Current.FlyoutAnimationSpeed == 0 ? 1 : 0.95;
            scaleYAnimation.To = 1.0;
            scaleYAnimation.Duration = new Duration(TimeSpan.FromMilliseconds(msDuration));
            scaleYAnimation.EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut };
        }

        AnimationHelper.ApplyDesiredFrameRate(storyboard, _settingsService.Current.EffectiveTargetFps);
        storyboard.Begin(window);
        WindowHelper.SetTopmost(window);
    }

    #endregion

    #region Window Close Transition Orchestration

    public void Close(MicaWindow window, bool alwaysBottom = false, MonitorInfo? selectedMonitor = null)
    {
        var eventTriggers = window.Triggers.Count > 0 ? window.Triggers[0] as EventTrigger : null;
        var beginStoryboard = eventTriggers?.Actions.Count > 0 ? eventTriggers.Actions[0] as BeginStoryboard : null;
        if (beginStoryboard == null) return;
        var storyboard = beginStoryboard.Storyboard;

        if (!TryGetStoryboardAnimations(storyboard, out var moveAnimation, out var opacityAnimation, out var scaleXAnimation, out var scaleYAnimation))
        {
            return;
        }

        var monitor = selectedMonitor != null ? selectedMonitor.Value : GetSelectedMonitor();

        // For Close(), the window is already correctly positioned on the target monitor.
        // We read its physical dimensions at its current location — NO position change, NO visible flash.
        var windowRect = WindowHelper.GetPlacement(window);

        ComputeFlyoutPlacement(
            alwaysBottom,
            monitor,
            windowRect.Width,
            windowRect.Height,
            out double windowLeft,
            out double fromTop,
            out double toTop);

        // Close animation is the reverse of Open:
        //   Start at the visible position (toTop) → slide/fade toward the offset position (fromTop).
        double closeDpiScale = monitor.dpiY > 0 ? monitor.dpiY : 96.0;
        window.Left = windowLeft * 96.0 / closeDpiScale;
        moveAnimation!.From = toTop * 96.0 / closeDpiScale;
        moveAnimation!.To = fromTop * 96.0 / closeDpiScale;

        int msDuration = GetDuration();
        var easing = GetEasingStyle(false);

        opacityAnimation!.From = 1;
        opacityAnimation!.To = _settingsService.Current.FlyoutAnimationSpeed == 0 ? 1 : 0;
        opacityAnimation!.Duration = new Duration(TimeSpan.FromMilliseconds(msDuration));
        opacityAnimation!.EasingFunction = easing;

        moveAnimation!.Duration = new Duration(TimeSpan.FromMilliseconds(msDuration));
        moveAnimation!.EasingFunction = easing;

        if (scaleXAnimation != null && scaleYAnimation != null)
        {
            scaleXAnimation.From = 1.0;
            scaleXAnimation.To = _settingsService.Current.FlyoutAnimationSpeed == 0 ? 1 : 0.95;
            scaleXAnimation.Duration = new Duration(TimeSpan.FromMilliseconds(msDuration));
            scaleXAnimation.EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseIn };

            scaleYAnimation.From = 1.0;
            scaleYAnimation.To = _settingsService.Current.FlyoutAnimationSpeed == 0 ? 1 : 0.95;
            scaleYAnimation.Duration = new Duration(TimeSpan.FromMilliseconds(msDuration));
            scaleYAnimation.EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseIn };
        }

        AnimationHelper.ApplyDesiredFrameRate(storyboard, _settingsService.Current.EffectiveTargetFps);
        storyboard.Begin(window);
    }

    #endregion
}
