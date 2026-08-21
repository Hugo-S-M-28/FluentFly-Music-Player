using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Views.Windows;
using static FluentFlyoutWPF.Helpers.Utils.MonitorUtil;

namespace FluentFlyoutWPF.Services.Coordinators;

public sealed class LockKeyFlyoutCoordinator : IDisposable
{
    #region Lock Key Coordinator State & Dependencies

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly IWindowManager _windowManager;
    private readonly ISettingsService _settingsService;
    private readonly IMonitorService _monitorService;
    private readonly TimeProvider _timeProvider;
    private readonly IFlyoutAnimationService _animationService;
    private LockWindow? _window;
    private long _closeRequestVersion;
    private bool _isHiding = true;
    private MonitorInfo _openedMonitor;

    public LockKeyFlyoutCoordinator(
        IWindowManager windowManager,
        ISettingsService settingsService,
        IMonitorService monitorService,
        TimeProvider timeProvider,
        IFlyoutAnimationService animationService)
    {
        _windowManager = windowManager;
        _settingsService = settingsService;
        _monitorService = monitorService;
        _timeProvider = timeProvider;
        _animationService = animationService;
    }

    #endregion

    #region HotKey Dispatcher & State Resolver

    public async Task HandleHotKeyAsync(int vkCode, bool isKeyDown)
    {
        if (isKeyDown ||
            !_settingsService.Current.LockKeysEnabled ||
            FullscreenDetector.IsFullscreenApplicationRunning(
                _settingsService.Current.DisableIfFullscreen))
        {
            return;
        }

        var request = LockKeyStateResolver.Resolve(
            vkCode,
            _settingsService.Current.LockKeysInsertEnabled,
            () => Keyboard.IsKeyToggled(Key.CapsLock),
            () => Keyboard.IsKeyToggled(Key.NumLock),
            () => Keyboard.IsKeyToggled(Key.Scroll));

        if (request != null)
        {
            await ShowAsync(request);
        }
    }

    #endregion

    #region Flyout Window Presentation & Animation Loop

    private async Task ShowAsync(LockKeyFlyoutRequest request)
    {
        try
        {
            _window ??= _windowManager.GetOrCreateLockWindow();
            string keyText = Application.Current.TryFindResource(request.ResourceKey)?.ToString() ?? request.FallbackText;
            string statusText = request.UsePressedText
                ? keyText
                : $"{keyText} {(Application.Current.TryFindResource(request.IsOn ? "LockWindow_LockOn" : "LockWindow_LockOff")?.ToString() ?? (request.IsOn ? "On" : "Off"))}";

            _window.ViewModel.UpdateState(statusText, request.IsOn);
            _window.ApplyVisualState(_animationService.GetDuration());
            WindowBlurHelper.ApplyWindowBackdrop(_window, _settingsService.Current);

            if (_isHiding)
            {
                _isHiding = false;
                _openedMonitor = GetPreferredTargetDisplay();
                if (!_window.IsVisible)
                {
                    _window.Show();
                }

                _animationService.Open(_window, true, _openedMonitor);
            }

            long closeRequestVersion = Interlocked.Increment(ref _closeRequestVersion);

            await Task.Delay(TimeSpan.FromMilliseconds(_settingsService.Current.LockKeysDuration), _timeProvider);
            if (closeRequestVersion != Volatile.Read(ref _closeRequestVersion))
            {
                return;
            }

            _animationService.Close(_window, true, _openedMonitor);
            _isHiding = true;
            await Task.Delay(TimeSpan.FromMilliseconds(_animationService.GetDuration()), _timeProvider);
            if (closeRequestVersion == Volatile.Read(ref _closeRequestVersion) && _isHiding)
            {
                WindowHelper.SetVisibility(_window, false);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer lock-key event owns the window lifetime.
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Error while showing the lock-key flyout");
        }
    }

    #endregion

    #region Target Monitor Selector

    private MonitorInfo GetPreferredTargetDisplay()
    {
        return _settingsService.Current.LockKeysMonitorPreference switch
        {
            1 => _monitorService.GetMonitorWithFocusedWindow(),
            2 => _monitorService.GetMonitorWithCursor(),
            _ => _monitorService.GetSelectedMonitor(_settingsService.Current.FlyoutSelectedMonitor),
        };
    }

    #endregion

    #region Resource Cleanup & Coordinator Teardown

    public void Dispose()
    {
        Interlocked.Increment(ref _closeRequestVersion);
        if (_window?.IsLoaded == true)
        {
            try
            {
                _window.Close();
            }
            catch
            {
                // Ignore shutdown-time window disposal races.
            }
        }
    }

    #endregion
}
