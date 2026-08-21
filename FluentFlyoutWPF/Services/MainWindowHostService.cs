// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Services.Coordinators;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using MicaWPF.Core.Extensions;
using Wpf.Ui.Tray;

namespace FluentFlyoutWPF.Contracts
{
    public interface IMainWindowHost : IDisposable
    {
        event EventHandler? Loaded;
        event EventHandler? PointerEntered;
        event EventHandler? Closed;
        event EventHandler? TrayLeftClicked;

        bool IsVisible { get; }
        bool IsPointerOver { get; }
        nint Handle { get; }

        void Hide();
        void SetVisible();
        void EnableBackdrop();
        void EnsureTopmost();
        void OpenAnimated();
        void CloseAnimated();
        void ApplyAccentColor(SolidColorBrush? brush, bool notifyOthers);
        void InitializePlatformHooks();
        Task RecreateTrayIconAsync(int maxAttempts = 3, int delayMs = 500);
        void Invoke(Action action);
        void InvokeAsync(Action action);
        void InvokeAsync(Func<Task> action);
    }
}

namespace FluentFlyoutWPF.Services
{
    public sealed class MainWindowHost : IMainWindowHost
    {
        #region Host Window Service Dependencies & Initialization Lifecycle

        private readonly MainWindow _window;
        private readonly MainWindowAccentColorApplier _accentColorApplier;
        private readonly IFlyoutAnimationService _animationService;
        private readonly SystemHookService _systemHookService;
        private readonly TrayIconCoordinator _trayIconCoordinator;
        private readonly RoutedEventHandler _loadedHandler;
        private readonly MouseEventHandler _pointerEnteredHandler;
        private readonly EventHandler _closedHandler;
        private readonly RoutedNotifyIconEvent _trayLeftClickHandler;
        private System.Windows.Threading.DispatcherTimer? _suspendTimer;
        private bool _disposed;

        public MainWindowHost(
            MainWindow window,
            UserSettings settings,
            Action notifyAccentChanged,
            Action updateNowPlayingForegrounds,
            IFlyoutAnimationService animationService,
            SystemHookService systemHookService,
            TrayIconCoordinator trayIconCoordinator)
        {
            _window = window;
            _animationService = animationService;
            _systemHookService = systemHookService;
            _trayIconCoordinator = trayIconCoordinator;
            _accentColorApplier = new MainWindowAccentColorApplier(
                window,
                settings,
                notifyAccentChanged,
                updateNowPlayingForegrounds);

            _loadedHandler = (_, _) => Loaded?.Invoke(this, EventArgs.Empty);
            _pointerEnteredHandler = (_, _) => PointerEntered?.Invoke(this, EventArgs.Empty);
            _closedHandler = (_, _) => Closed?.Invoke(this, EventArgs.Empty);
#pragma warning disable CS8622 // WPF-UI Tray 4.3 ships mismatched nullable delegate metadata.
            _trayLeftClickHandler = (_, _) => TrayLeftClicked?.Invoke(this, EventArgs.Empty);
#pragma warning restore CS8622

            _window.Loaded += _loadedHandler;
            _window.MouseEnter += _pointerEnteredHandler;
            _window.Closed += _closedHandler;
            _window.nIcon.LeftClick += _trayLeftClickHandler;
        }

        #endregion

        #region Window State & Topmost Operations

        public event EventHandler? Loaded;
        public event EventHandler? PointerEntered;
        public event EventHandler? Closed;
        public event EventHandler? TrayLeftClicked;

        public bool IsVisible => _window.IsVisible;
        public bool IsPointerOver => _window.IsMouseOver;
        public nint Handle => new WindowInteropHelper(_window).Handle;

        public void Hide() => _window.Hide();
        public void SetVisible() => _window.Visibility = Visibility.Visible;
        public void EnableBackdrop() => _window.EnableBackdrop();
        public void EnsureTopmost() => WindowHelper.SetTopmost(_window);

        #endregion

        #region Animation Suspension & Execution

        public void OpenAnimated() => SuspendSizeAnimation(_animationService.GetDuration(), () => _animationService.Open(_window));
        public void CloseAnimated() => SuspendSizeAnimation(_animationService.GetDuration(), () => _animationService.Close(_window));

        /// <summary>
        /// Temporarily disables the <see cref="AnimatedWindowHeightBehavior"/>
        /// so that the show/close storyboard animation isn't competing with the
        /// size-animation behavior while it runs.
        /// </summary>
        private void SuspendSizeAnimation(int durationMs, Action action)
        {
            AnimatedWindowHeightBehavior.SetIsSuspended(_window, true);
            try
            {
                action();
            }
            finally
            {
                // Re-enable after the animation has had time to complete.
                if (_suspendTimer == null)
                {
                    _suspendTimer = new System.Windows.Threading.DispatcherTimer();
                    _suspendTimer.Tick += (_, _) =>
                    {
                        _suspendTimer.Stop();
                        AnimatedWindowHeightBehavior.SetIsSuspended(_window, false);
                    };
                }
                else
                {
                    _suspendTimer.Stop();
                }

                _suspendTimer.Interval = TimeSpan.FromMilliseconds(durationMs);
                _suspendTimer.Start();
            }
        }

        #endregion

        #region Accent, Hooks & Tray Relays

        public void ApplyAccentColor(SolidColorBrush? brush, bool notifyOthers) =>
            _accentColorApplier.ApplyAccentColor(brush, notifyOthers);
        public void InitializePlatformHooks() => _systemHookService.Initialize(_window);
        public Task RecreateTrayIconAsync(int maxAttempts = 3, int delayMs = 500) =>
            _trayIconCoordinator.RecreateTrayIconAsync(
                _window.nIcon,
                maxAttempts,
                delayMs);

        #endregion

        #region Dispatcher Execution & Resource Disposal

        public void Invoke(Action action) => _window.Dispatcher.Invoke(action);
        public void InvokeAsync(Action action) => _ = _window.Dispatcher.InvokeAsync(action);
        public void InvokeAsync(Func<Task> action) => _ = _window.Dispatcher.InvokeAsync(action);
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _suspendTimer?.Stop();
            _window.Loaded -= _loadedHandler;
            _window.MouseEnter -= _pointerEnteredHandler;
            _window.Closed -= _closedHandler;
            _window.nIcon.LeftClick -= _trayLeftClickHandler;
        }

        #endregion
    }
}
