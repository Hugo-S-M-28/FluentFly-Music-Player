using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Diagnostics;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using FluentFlyoutWPF.Views.Windows;
using Microsoft.Extensions.DependencyInjection;

namespace FluentFlyoutWPF.Services;

public sealed class WindowManager : IWindowManager, IDisposable
{
    #region Window Factory Dependencies & Managed State

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly PerformanceMeasurementSession _performanceSession;
    private readonly Dictionary<Window, IServiceScope> _windowScopes = [];
    private SettingsWindow? _settingsWindow;
    private AudioEffectsSettingsWindow? _audioEffectsSettingsWindow;
    private TaskbarWindow? _taskbarWindow;
    private LockWindow? _lockWindow;
    private readonly Dictionary<string, EditTrackWindow> _editTrackWindows = [];

    public WindowManager(
        IServiceScopeFactory scopeFactory,
        PerformanceMeasurementSession performanceSession)
    {
        _scopeFactory = scopeFactory;
        _performanceSession = performanceSession;
    }

    #endregion

    #region Settings & Feature Dialog Factories

    public void ShowSettings(SettingsSection section = SettingsSection.Home)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            _settingsWindow ??= CreateSettingsWindow();
            ShowAndActivate(_settingsWindow);

            _settingsWindow.NavigateToSection(section);
        });
    }

    public void ShowEditTrack(TrackModel track, bool lyricsOnly = false)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            if (_editTrackWindows.TryGetValue(track.FilePath, out var existingWindow))
            {
                if (existingWindow.WindowState == WindowState.Minimized)
                {
                    existingWindow.WindowState = WindowState.Normal;
                }

                if (lyricsOnly)
                {
                    existingWindow.SelectLyricsTab();
                }

                ShowAndActivate(existingWindow);
                return;
            }

            IServiceScope scope = _scopeFactory.CreateScope();
            var viewModel = ActivatorUtilities.CreateInstance<EditTrackWindowViewModel>(
                scope.ServiceProvider,
                track);
            var window = new EditTrackWindow(viewModel)
            {
                Owner = GetOwnerWindow()
            };
            TrackScope(window, scope);

            if (lyricsOnly)
            {
                window.Loaded += (_, _) => window.SelectLyricsTab();
            }

            _editTrackWindows[track.FilePath] = window;
            window.Closed += (_, _) => _editTrackWindows.Remove(track.FilePath);
            window.Show();
        });
    }

    public void ShowEqualizer()
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            _audioEffectsSettingsWindow ??= CreateSingletonWindow<AudioEffectsSettingsWindow>(() => _audioEffectsSettingsWindow = null);
            ShowAndActivate(_audioEffectsSettingsWindow);
        });
    }

    public void ShowManageLibrary()
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            var window = CreateScopedWindow<ManageLibraryWindow>();
            window.Owner = GetOwnerWindow();
            window.ShowDialog();
        });
    }

    #endregion

    #region Taskbar & Notification Windows

    public ITaskbarWindowHost ShowTaskbarWindow()
    {
        return Application.Current.Dispatcher.Invoke(() =>
        {
            _taskbarWindow ??= CreateSingletonWindow<TaskbarWindow>(() => _taskbarWindow = null, showImmediately: true, assignOwner: false);
            if (!_taskbarWindow.IsVisible)
            {
                _taskbarWindow.Show();
            }

            return _taskbarWindow;
        });
    }

    public ITaskbarWindowHost RecreateTaskbarWindow()
    {
        return Application.Current.Dispatcher.Invoke(() =>
        {
            if (_taskbarWindow != null)
            {
                try
                {
                    _taskbarWindow.Close();
                }
                catch
                {
                    // Ignored while recreating
                }
            }

            _taskbarWindow = CreateSingletonWindow<TaskbarWindow>(() => _taskbarWindow = null, showImmediately: true, assignOwner: false);
            return _taskbarWindow;
        });
    }

    public NextUpWindow CreateNextUp(NextUpPresentation presentation)
    {
        return Application.Current.Dispatcher.Invoke(() =>
        {
            var window = CreateScopedWindow<NextUpWindow>();
            window.ViewModel.Configure(presentation);
            return window;
        });
    }

    public LockWindow GetOrCreateLockWindow()
    {
        return Application.Current.Dispatcher.Invoke(() =>
        {
            _lockWindow ??= CreateSingletonWindow<LockWindow>(() => _lockWindow = null, assignOwner: false);
            return _lockWindow;
        });
    }

    #endregion

    #region Scoped Window Management & Activation

    private SettingsWindow CreateSettingsWindow()
    {
        var window = CreateScopedWindow<SettingsWindow>();
        window.Closed += (_, _) => _settingsWindow = null;
        return window;
    }

    private TWindow CreateSingletonWindow<TWindow>(Action onClosed, bool showImmediately = false, bool assignOwner = true)
        where TWindow : Window
    {
        var window = CreateScopedWindow<TWindow>();
        window.Closed += (_, _) => onClosed();

        if (assignOwner && window.Owner == null && window != Application.Current.MainWindow)
        {
            window.Owner = GetOwnerWindow();
        }

        if (showImmediately)
        {
            window.Show();
        }

        return window;
    }

    private static Window GetOwnerWindow()
    {
        return Application.Current.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive)
            ?? Application.Current.MainWindow
            ?? Application.Current.Windows.OfType<Window>().FirstOrDefault()
            ?? throw new InvalidOperationException("No active window is available to own the requested window.");
    }

    private static void ShowAndActivate(Window window)
    {
        if (!window.IsVisible)
        {
            window.Show();
        }

        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
        window.Focus();
    }

    private TWindow CreateScopedWindow<TWindow>() where TWindow : Window
    {
        IServiceScope scope = _scopeFactory.CreateScope();
        try
        {
            var window = scope.ServiceProvider.GetRequiredService<TWindow>();
            TrackScope(window, scope);
            return window;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    private void TrackScope(Window window, IServiceScope scope)
    {
        _windowScopes.Add(window, scope);
        window.Loaded += ActivateViewModel;
        window.Closed += ReleaseScope;
    }

    private static void ActivateViewModel(object sender, RoutedEventArgs e)
    {
        if (sender is Window { DataContext: IViewLifecycleAware lifecycle })
        {
            lifecycle.OnActivated();
        }
    }

    private void ReleaseScope(object? sender, EventArgs e)
    {
        if (sender is not Window window)
        {
            return;
        }

        window.Closed -= ReleaseScope;
        window.Loaded -= ActivateViewModel;
        if (window.DataContext is IViewLifecycleAware lifecycle)
        {
            lifecycle.OnDeactivated();
            lifecycle.OnClosed();
        }
        if (_windowScopes.Remove(window, out IServiceScope? scope))
        {
            scope.Dispose();
            _performanceSession.RecordTransientWindowClosed();
        }
    }

    #endregion

    #region Window Lifecycle Teardown & Scope Disposal

    public void Dispose()
    {
        foreach ((Window window, IServiceScope scope) in _windowScopes.ToArray())
        {
            window.Closed -= ReleaseScope;
            window.Loaded -= ActivateViewModel;
            if (window.DataContext is IViewLifecycleAware lifecycle)
            {
                lifecycle.OnDeactivated();
                lifecycle.OnClosed();
            }
            if (window.IsLoaded)
            {
                window.Close();
            }
            scope.Dispose();
        }
        _windowScopes.Clear();
    }

    #endregion
}
