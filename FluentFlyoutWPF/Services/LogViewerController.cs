using System.Windows;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Views.Windows;
using Microsoft.Extensions.DependencyInjection;
using NLog;

namespace FluentFlyoutWPF.Services;

public sealed class LogViewerController : IDisposable
{
    #region Log Viewer Controller Dependencies & Initialization Lifecycle

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ISettingsService _settingsService;
    private IServiceScope? _activeScope;
    private LogViewerWindow? _activeWindow;
    private bool _disposed;

    public LogViewerController(
        IServiceScopeFactory scopeFactory,
        ISettingsService settingsService)
    {
        _scopeFactory = scopeFactory;
        _settingsService = settingsService;
    }

    #endregion

    #region Viewer Lifetime & Window Activation

    public void OpenViewer()
    {
        if (!DeveloperModePolicy.IsAvailable ||
            !_settingsService.Current.DeveloperModeEnabled)
        {
            Logger.Warn("Live log viewer request ignored because developer mode is unavailable or disabled");
            return;
        }

        Application.Current.Dispatcher.Invoke(() =>
        {
            if (_activeWindow is null)
            {
                _activeScope = _scopeFactory.CreateScope();
                try
                {
                    _activeWindow =
                        _activeScope.ServiceProvider.GetRequiredService<LogViewerWindow>();
                    _activeWindow.Owner = GetOwner();
                    _activeWindow.Closed += OnWindowClosed;
                    _activeWindow.Show();
                }
                catch
                {
                    ReleaseWindow();
                    throw;
                }
            }
            else
            {
                if (_activeWindow.WindowState == WindowState.Minimized)
                {
                    _activeWindow.WindowState = WindowState.Normal;
                }

                _activeWindow.Activate();
                _activeWindow.Focus();
            }
        });
    }

    public void CloseViewer()
    {
        if (Application.Current is null)
        {
            ReleaseWindow();
            return;
        }

        Application.Current.Dispatcher.Invoke(() =>
        {
            if (_activeWindow is not null)
            {
                _activeWindow.Close();
            }
            else
            {
                ReleaseWindow();
            }
        });
    }

    private static Window? GetOwner() =>
        Application.Current.Windows
            .OfType<Window>()
            .FirstOrDefault(window => window.IsActive)
        ?? Application.Current.MainWindow;

    #endregion

    #region Window Cleanup & Scope Disposal

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        ReleaseWindow();
    }

    private void ReleaseWindow()
    {
        if (_activeWindow is not null)
        {
            _activeWindow.Closed -= OnWindowClosed;
            _activeWindow = null;
        }

        _activeScope?.Dispose();
        _activeScope = null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CloseViewer();
        GC.SuppressFinalize(this);
    }

    #endregion
}
