// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows;
using System.Windows.Media.Animation;

namespace FluentFlyoutWPF.Behaviors;

/// <summary>
/// Smoothly animates the <see cref="Window.Height"/> and <see cref="Window.Width"/>
/// of a <see cref="System.Windows.Window"/> whenever the bound view model's
/// <c>WindowHeight</c> / <c>WindowWidth</c> properties change.
///
/// Designed to play nicely with the existing <see cref="FlyoutAnimationService"/>:
/// <see cref="IsSuspended"/> can be flipped on during show/close animations so the
/// two never fight each other.
/// </summary>
public static class AnimatedWindowHeightBehavior
{
    #region Attached Dependency Properties & Accessors

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(AnimatedWindowHeightBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty IsSuspendedProperty =
        DependencyProperty.RegisterAttached(
            "IsSuspended",
            typeof(bool),
            typeof(AnimatedWindowHeightBehavior),
            new PropertyMetadata(false));

    // Per-window bookkeeping so multiple windows could (theoretically) coexist.
    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached(
            "State",
            typeof(WindowState),
            typeof(AnimatedWindowHeightBehavior),
            new PropertyMetadata(null));

    private const double AnimationDurationMs = 250d;

    public static bool GetIsEnabled(DependencyObject obj) =>
        (bool)obj.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject obj, bool value) =>
        obj.SetValue(IsEnabledProperty, value);

    public static bool GetIsSuspended(DependencyObject obj) =>
        (bool)obj.GetValue(IsSuspendedProperty);

    public static void SetIsSuspended(DependencyObject obj, bool value) =>
        obj.SetValue(IsSuspendedProperty, value);

    private static WindowState? GetState(Window window) =>
        (WindowState?)window.GetValue(StateProperty);

    private static void SetState(Window window, WindowState? state) =>
        window.SetValue(StateProperty, state);

    #endregion

    #region Behavior Attachment & State Management

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Window window)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            var state = new WindowState();
            SetState(window, state);
            window.DataContextChanged += state.OnDataContextChanged;
            window.Loaded += state.OnLoaded;
            window.Unloaded += state.OnUnloaded;
        }
        else
        {
            var state = GetState(window);
            if (state != null)
            {
                window.DataContextChanged -= state.OnDataContextChanged;
                window.Loaded -= state.OnLoaded;
                window.Unloaded -= state.OnUnloaded;
                state.Dispose(window);
                SetState(window, null);
            }
        }
    }

    #endregion

    #region Nested WindowState Class

    /// <summary>
    /// Holds the per-window subscription state. Watches the view model for
    /// <c>WindowWidth</c> / <c>WindowHeight</c> changes and animates the
    /// window accordingly.
    /// </summary>
    private sealed class WindowState
    {
        #region Window Lifecycle & DataContext Synchronization

        private Window? _window;
        private System.ComponentModel.INotifyPropertyChanged? _vm;
        private bool _isApplying;

        public void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is not Window w || w.DataContext == null)
            {
                return;
            }
            _window = w;
            HookVm(w.DataContext);
            ApplyImmediately(w);
        }

        public void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (sender is Window w)
            {
                Dispose(w);
            }
        }

        public void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is not Window w)
            {
                return;
            }
            UnhookVm();
            _window = w;
            if (e.NewValue != null)
            {
                HookVm(e.NewValue);
                ApplyImmediately(w);
            }
        }

        public void Dispose(Window window)
        {
            UnhookVm();
            _window = null;
        }

        private void HookVm(object vm)
        {
            if (vm is System.ComponentModel.INotifyPropertyChanged inpc)
            {
                _vm = inpc;
                _vm.PropertyChanged += OnVmPropertyChanged;
            }
        }

        private void UnhookVm()
        {
            if (_vm != null)
            {
                _vm.PropertyChanged -= OnVmPropertyChanged;
                _vm = null;
            }
        }

        #endregion

        #region Property Change Event & Smooth Animation Dispatcher

        private void OnVmPropertyChanged(
            object? sender,
            System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_window == null || _isApplying)
            {
                return;
            }

            if (e.PropertyName is not ("WindowWidth" or "WindowHeight"))
            {
                return;
            }

            // _vm is guaranteed non-null because the only path that subscribes
            // is HookVm (called from OnLoaded/OnDataContextChanged) and we
            // unhook in UnhookVm before nulling the field.
            object vm = _vm!;
            var window = _window;
            double? newWidth = TryGetPropertyDouble(vm, "WindowWidth");
            double? newHeight = TryGetPropertyDouble(vm, "WindowHeight");

            if (GetIsSuspended(window) || !GetIsEnabled(window))
            {
                ApplyImmediately(window);
                return;
            }

            if (newHeight.HasValue)
            {
                AnimateProperty(window, Window.HeightProperty, window.Height, newHeight.Value);
            }

            if (newWidth.HasValue)
            {
                AnimateProperty(window, Window.WidthProperty, window.Width, newWidth.Value);
            }
        }

        private void ApplyImmediately(Window window)
        {
            if (window.DataContext is null)
            {
                return;
            }

            object vm = window.DataContext;
            _isApplying = true;
            try
            {
                double? newWidth = TryGetPropertyDouble(vm, "WindowWidth");
                double? newHeight = TryGetPropertyDouble(vm, "WindowHeight");

                if (newHeight.HasValue)
                {
                    window.BeginAnimation(Window.HeightProperty, null);
                    window.Height = newHeight.Value;
                }

                if (newWidth.HasValue)
                {
                    window.BeginAnimation(Window.WidthProperty, null);
                    window.Width = newWidth.Value;
                }
            }
            finally
            {
                _isApplying = false;
            }
        }

        private static double? TryGetPropertyDouble(object vm, string propertyName)
        {
            var prop = vm.GetType().GetProperty(propertyName);
            if (prop?.GetValue(vm) is double d)
            {
                return d;
            }
            return null;
        }

        private static void AnimateProperty(
            Window window,
            DependencyProperty property,
            double fromValue,
            double toValue)
        {
            if (Math.Abs(fromValue - toValue) < 0.5)
            {
                return;
            }

            var animation = new DoubleAnimation
            {
                From = fromValue,
                To = toValue,
                Duration = new Duration(TimeSpan.FromMilliseconds(AnimationDurationMs)),
                EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseInOut }
            };
            FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(animation);

            // Cleanly replace any in-progress animation on the same property.
            window.BeginAnimation(property, null);
            window.BeginAnimation(property, animation);
        }

        #endregion
    }

    #endregion
}
