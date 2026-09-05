using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using static FluentFlyoutWPF.Helpers.Native.NativeMethods;

namespace FluentFlyoutWPF.Views.Windows;

/// <summary>
/// Interaction logic for TaskbarWindow.xaml
/// </summary>
public partial class TaskbarWindow : Window, ITaskbarWindowHost
{
    #region Host Window State & Automation Fields

    private static readonly NLog.Logger Logger =
        NLog.LogManager.GetCurrentClassLogger();

    private IntPtr _trayHandle;
    private AutomationElement? _widgetElement;
    private AutomationElement? _trayElement;
    private AutomationElement? _taskbarFrameElement;
    private int _lastSelectedMonitor = -1;
    private bool _positionUpdateInProgress;
    private readonly ConcurrentDictionary<string, Task> _pendingAutomationTasks = new();

    public TaskbarWindowViewModel ViewModel { get; private set; } = null!;

    #endregion

    #region Constructor & Initialization

    public TaskbarWindow(
        TaskbarWindowViewModel viewModel,
        IAudioSpectrumSource spectrumSource,
        IAlchemyFrameScheduler frameScheduler) : this()
    {
        ViewModel = viewModel;
        WindowHelper.SetNoActivate(this);
        WindowHelper.SetTopmost(this);

        MediaBackdropBehavior.SetSpectrumSource(
            TaskbarBackgroundImage,
            spectrumSource);

        MediaBackdropBehavior.SetFrameScheduler(
            TaskbarBackgroundImage,
            frameScheduler);

        MediaBackdropBehavior.SetSpectrumSource(
            this,
            spectrumSource);

        MediaBackdropBehavior.SetFrameScheduler(
            this,
            frameScheduler);

        DataContext = ViewModel;
    }

    #endregion

    #region ITaskbarWindowHost Implementation

    public bool HasThreadAccess() =>
        Dispatcher.CheckAccess();

    public Task InvokeAsync(Func<Task> callback) =>
        Dispatcher.InvokeAsync(callback).Task.Unwrap();

    public Task UpdatePlaybackAsync(
        string title,
        string artist,
        BitmapImage? artwork,
        GlobalSystemMediaTransportControlsSessionPlaybackStatus? playbackStatus,
        GlobalSystemMediaTransportControlsSessionPlaybackControls? playbackControls = null) =>
        ViewModel.UpdatePlaybackAsync(
            title,
            artist,
            artwork,
            playbackStatus,
            playbackControls);

    public void SetExplorerRestarting(bool isRestarting) =>
        ViewModel.IsExplorerRestarting = isRestarting;

    public void UpdateProgress(double currentSeconds, double totalSeconds) =>
        ViewModel.UpdateProgress(currentSeconds, totalSeconds);

    #endregion

    #region Native Message Hook & Interop

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        if (PresentationSource.FromDependencyObject(this) is HwndSource source)
        {
            source.AddHook(WindowProc);
        }
    }

    private static IntPtr WindowProc(
        IntPtr hwnd,
        int msg,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        // Some interface mods may collect information from all windows associated with the taskbar,
        // causing the widget and the entire taskbar to freeze.
        // For example, Nilesoft Shell and "Click on empty taskbar space" from Windhawk.
        // Therefore, we are preventing the propagation of this message.
        // Also prevents the widget from blocking taskbar's message processing, which is another source of freezes.
        switch (msg)
        {
            case 0x003D: // WM_GETOBJECT
            case 0x0018: // WM_SHOWWINDOW
            case 0x0046: // WM_WINDOWPOSCHANGING - Triggers during alt-tabs, window changes
            case 0x0083: // WM_NCCALCSIZE - Can trigger layout storms
            case 0x0281: // WM_IME_SETCONTEXT - IME conflicts
            case 0x0282: // WM_IME_NOTIFY
                handled = true;
                return IntPtr.Zero;
        }

        return IntPtr.Zero;
    }

    #endregion

    #region Window Lifetime & Event Subscriptions

    private void Window_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        ViewModel.PositionRefreshRequested -= ViewModelOnPositionRefreshRequested;
        ViewModel.PositionRefreshRequested += ViewModelOnPositionRefreshRequested;
        ViewModel.ThemeRefreshRequested -= ViewModelOnThemeRefreshRequested;
        ViewModel.ThemeRefreshRequested += ViewModelOnThemeRefreshRequested;
        ViewModel.PlaybackVisualRefreshRequested -= ViewModelOnPlaybackVisualRefreshRequested;
        ViewModel.PlaybackVisualRefreshRequested += ViewModelOnPlaybackVisualRefreshRequested;
        ViewModel.VisibilityRequested -= ViewModelOnVisibilityRequested;
        ViewModel.VisibilityRequested += ViewModelOnVisibilityRequested;

        ViewModel.ActivateWindowMessaging();
        ViewModel.StartPositionPolling();

        SetupWindow();
        RefreshTaskbarBackdrops();
    }

    private void ViewModelOnPositionRefreshRequested(
        object? sender,
        EventArgs e)
    {
        _ = Dispatcher.InvokeAsync(UpdatePositionAsync);
    }

    private void ViewModelOnThemeRefreshRequested(
        object? sender,
        EventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            FluentFlyoutWPF.Helpers.Utils.AccentResourceHelper.RefreshAccentResources(ViewModel.Settings);
            RefreshTaskbarBackdrops();
        });
    }

    private void ViewModelOnPlaybackVisualRefreshRequested(
        object? sender,
        TaskbarPlaybackVisualEventArgs e)
    {
        _ = Dispatcher.InvokeAsync(() =>
        {
            Widget.PlayEntranceAnimation(e.TrackChanged);
            TaskbarVisualizer.UpdateBackground(e.Icon);
            RefreshTaskbarBackdrops();
            UpdatePosition();
        });
    }

    private void ViewModelOnVisibilityRequested(
        object? sender,
        bool isVisible)
    {
        _ = Dispatcher.InvokeAsync(() =>
        {
            Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        });
    }

    private void RefreshTaskbarBackdrops()
    {
        MediaBackdropBehavior.Refresh(TaskbarBackgroundImage);
    }

    protected override void OnClosed(EventArgs e)
    {
        ViewModel.PositionRefreshRequested -= ViewModelOnPositionRefreshRequested;
        ViewModel.ThemeRefreshRequested -= ViewModelOnThemeRefreshRequested;
        ViewModel.PlaybackVisualRefreshRequested -= ViewModelOnPlaybackVisualRefreshRequested;
        ViewModel.VisibilityRequested -= ViewModelOnVisibilityRequested;
        ViewModel.Dispose();

        base.OnClosed(e);
    }

    #endregion

    #region Taskbar Handle & Monitor Resolution

    private IntPtr GetSelectedTaskbarHandle(out bool isMainTaskbarSelected)
    {
        string selectedMonitorDeviceId =
            ViewModel.SelectedMonitorDeviceId;

        isMainTaskbarSelected = true;

        // Get the main taskbar and check if it is on the selected monitor.
        var mainHwnd = FindWindow("Shell_TrayWnd", null);
        if (MonitorUtil.GetMonitor(mainHwnd).deviceId == selectedMonitorDeviceId)
        {
            return mainHwnd;
        }

        if (ViewModel.MonitorCount == 1)
        {
            return mainHwnd;
        }

        isMainTaskbarSelected = false;
        if (ViewModel.MonitorCount == 2)
        {
            var hwnd = FindWindow("Shell_SecondaryTrayWnd", null);
            if (MonitorUtil.GetMonitor(hwnd).deviceId == selectedMonitorDeviceId)
            {
                return hwnd;
            }

            isMainTaskbarSelected = true;
            return mainHwnd;
        }

        // If there are more than two monitors, enumerate all existing windows
        // to find all Shell_SecondaryTrayWnd among them.
        IntPtr secondHwnd = IntPtr.Zero;
        StringBuilder className = new(256);

        IntPtr CheckWindowClass(IntPtr wnd)
        {
            GetClassName(wnd, className, className.Capacity);
            if (className.ToString() == "Shell_SecondaryTrayWnd" &&
                MonitorUtil.GetMonitor(wnd).deviceId == selectedMonitorDeviceId)
            {
                return wnd;
            }

            return IntPtr.Zero;
        }

        if (mainHwnd != IntPtr.Zero)
        {
            uint threadId = GetWindowThreadProcessId(mainHwnd, IntPtr.Zero);
            EnumThreadWindows(threadId, (wnd, param) =>
            {
                secondHwnd = CheckWindowClass(wnd);
                return secondHwnd == IntPtr.Zero;
            }, IntPtr.Zero);

            if (secondHwnd != IntPtr.Zero)
            {
                return secondHwnd;
            }
        }

        EnumWindows((wnd, param) =>
        {
            secondHwnd = CheckWindowClass(wnd);
            return secondHwnd == IntPtr.Zero;
        }, IntPtr.Zero);

        if (secondHwnd != IntPtr.Zero)
        {
            return secondHwnd;
        }

        isMainTaskbarSelected = true;
        return mainHwnd;
    }

    #endregion

    #region Window Shell Embedding & Setup

    private void SetupWindow()
    {
        try
        {
            var interop = new WindowInteropHelper(this);
            IntPtr taskbarWindowHandle = interop.Handle;

            IntPtr taskbarHandle =
                GetSelectedTaskbarHandle(out bool isMainTaskbarSelected);

            // This prevents the window from trying to float above the taskbar as a separate entity
            int style = GetWindowLong(taskbarWindowHandle, GWL_STYLE);
            style = (style & ~WS_POPUP) | WS_CHILD;
            SetWindowLong(taskbarWindowHandle, GWL_STYLE, style);

            if (taskbarHandle != IntPtr.Zero)
            {
                SetParent(taskbarWindowHandle, taskbarHandle);
            }
            else
            {
                Logger.Warn("Taskbar handle is NULL during setup — the Taskbar may not be loaded yet.");
            }

            _ = CalculateAndSetPositionAsync(
                taskbarHandle,
                taskbarWindowHandle,
                isMainTaskbarSelected);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Taskbar Widget error during setup");
        }
    }

    #endregion

    #region Window Region Clipping

    private void UpdateWindowRegion(
        IntPtr windowHandle,
        params Rect[] rects)
    {
        IntPtr rgn = CreateRectRgn(0, 0, 0, 0);

        foreach (var r in rects)
        {
            if (r == Rect.Empty)
            {
                continue;
            }

            IntPtr newRgn =
                CreateRectRgn(
                    (int)r.Left,
                    (int)r.Top,
                    (int)r.Right,
                    (int)r.Bottom);

            if (newRgn == IntPtr.Zero)
            {
                Logger.Error($"Taskbar Widget error during CreateRectRgn({(int)r.Left}, {(int)r.Top}, {(int)r.Right}, {(int)r.Bottom}).");
                goto on_error;
            }

            if (CombineRgn(rgn, rgn, newRgn, 2 /*RGN_OR*/) == 0)
            {
                Logger.Error($"Taskbar Widget error during CombineRgn. Combined regions: {string.Join(", ", rects.Select(i => $"RECT({(int)i.Left}, {(int)i.Top}, {(int)i.Right}, {(int)i.Bottom})"))}");
                DeleteObject(newRgn);
                goto on_error;
            }

            DeleteObject(newRgn);
        }

        if (SetWindowRgn(windowHandle, rgn, true) == 0)
        {
            Logger.Error("Taskbar Widget error during SetWindowRgn.");
            goto on_error;
        }

        return;

    on_error:
        DeleteObject(rgn);
        if (SetWindowRgn(windowHandle, IntPtr.Zero, true) == 0)
        {
            Logger.Error("Taskbar Widget error during window region reset.");
        }
    }

    #endregion

    #region Taskbar Positioning Engine

    private void UpdatePosition()
    {
        _ = UpdatePositionAsync();
    }

    private async Task UpdatePositionAsync()
    {
        if (ViewModel.IsExplorerRestarting)
        {
            return;
        }

        if (!ViewModel.TaskbarWidgetEnabled)
        {
            return;
        }

        try
        {
            var interop = new WindowInteropHelper(this);
            IntPtr taskbarHandle =
                GetSelectedTaskbarHandle(out bool isMainTaskbarSelected);

            if (interop.Handle == IntPtr.Zero)
            {
                if (ViewModel.IsExplorerRestarting)
                {
                    Logger.Info("Skipping TaskbarWindow recovery during Explorer restart");
                    return;
                }

                ViewModel.StopPositionPolling();

                try
                {
                    ViewModel.RequestWindowRecreation();
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Failed to signal MainWindow to recover Taskbar Widget window");
                }

                return;
            }

            if (GetParent(interop.Handle) != taskbarHandle && taskbarHandle != IntPtr.Zero)
            {
                SetParent(interop.Handle, taskbarHandle);
            }

            if (taskbarHandle != IntPtr.Zero && interop.Handle != IntPtr.Zero)
            {
                await CalculateAndSetPositionAsync(
                    taskbarHandle,
                    interop.Handle,
                    isMainTaskbarSelected);
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Taskbar Widget error during position update");
        }
    }

    private async Task CalculateAndSetPositionAsync(
        IntPtr taskbarHandle,
        IntPtr taskbarWindowHandle,
        bool isMainTaskbarSelected)
    {
        if (_positionUpdateInProgress)
        {
            return;
        }

        _positionUpdateInProgress = true;

        try
        {
            double dpiScale =
                GetDpiForWindow(taskbarHandle) / 96.0;

            if (dpiScale <= 0)
            {
                return;
            }

            if (_lastSelectedMonitor != ViewModel.TaskbarWidgetSelectedMonitor)
            {
                ResetTaskbarElementCaches();
            }

            RECT taskbarRect;

            (bool success, Rect result) =
                await GetTaskbarFrameRectAsync(taskbarHandle);

            if (success)
            {
                taskbarRect = new RECT
                {
                    Left = (int)result.Left,
                    Top = (int)result.Top,
                    Right = (int)result.Right,
                    Bottom = (int)result.Bottom
                };
            }
            else
            {
                GetWindowRect(taskbarHandle, out taskbarRect);
            }

            int taskbarHeight = taskbarRect.Bottom - taskbarRect.Top;
            int taskbarWidth = taskbarRect.Right - taskbarRect.Left;

            int containerWidth = taskbarWidth;
            int containerHeight = taskbarHeight;

            POINT containerPos = new()
            {
                X = taskbarRect.Left,
                Y = taskbarRect.Top
            };

            ScreenToClient(taskbarHandle, ref containerPos);

            SetWindowPos(
                taskbarWindowHandle,
                0,
                containerPos.X,
                containerPos.Y,
                containerWidth,
                containerHeight,
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS | SWP_SHOWWINDOW);

            TaskbarLayoutPlan layoutPlan =
                await CreateLayoutPlanAsync(
                    taskbarHandle,
                    taskbarRect,
                    dpiScale,
                    isMainTaskbarSelected);

            ApplyLayoutPlan(layoutPlan, dpiScale);

            UpdateWindowRegion(
                taskbarWindowHandle,
                GetBackdropBounds(layoutPlan));

            _lastSelectedMonitor =
                ViewModel.TaskbarWidgetSelectedMonitor;
        }
        finally
        {
            _positionUpdateInProgress = false;
        }
    }

    #endregion

    #region Layout Plan Execution & Bounds Updates

    private async Task<TaskbarLayoutPlan> CreateLayoutPlanAsync(
        IntPtr taskbarHandle,
        RECT taskbarRect,
        double dpiScale,
        bool isMainTaskbarSelected)
    {
        LayoutRect? nativeWidgetBounds = null;
        LayoutRect? trayBounds = null;

        try
        {
            (bool foundWidget, Rect widgetRect) =
                await GetTaskbarWidgetRectAsync(taskbarHandle);

            if (foundWidget)
            {
                nativeWidgetBounds =
                    ToRelativeTaskbarLayoutRect(widgetRect, taskbarRect);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to query Widgets button bounds.");
            _widgetElement = null;
        }

        try
        {
            if (!isMainTaskbarSelected)
            {
                (bool foundTray, Rect secondaryTrayRect) =
                    await GetSystemTrayRectAsync(taskbarHandle);

                if (foundTray)
                {
                    trayBounds =
                        ToRelativeTaskbarLayoutRect(secondaryTrayRect, taskbarRect);
                }
            }
            else
            {
                if (_trayHandle == IntPtr.Zero ||
                    _lastSelectedMonitor != ViewModel.TaskbarWidgetSelectedMonitor)
                {
                    _trayHandle =
                        FindWindowEx(
                            taskbarHandle,
                            IntPtr.Zero,
                            "TrayNotifyWnd",
                            null);
                }

                if (_trayHandle != IntPtr.Zero)
                {
                    GetWindowRect(_trayHandle, out RECT trayRect);
                    trayBounds =
                        ToRelativeTaskbarLayoutRect(
                            new Rect(
                                trayRect.Left,
                                trayRect.Top,
                                trayRect.Right - trayRect.Left,
                                trayRect.Bottom - trayRect.Top),
                            taskbarRect);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to query system tray bounds.");
            _trayElement = null;
            _trayHandle = IntPtr.Zero;
        }

        var (logicalWidth, logicalHeight) =
            Widget.CalculateSize(dpiScale);

        return ViewModel.CalculateLayout(
            new TaskbarLayoutInput(
                taskbarRect.Right - taskbarRect.Left,
                taskbarRect.Bottom - taskbarRect.Top,
                dpiScale,
                logicalWidth,
                logicalHeight,
                TaskbarVisualizer.Width,
                TaskbarVisualizer.Height,
                nativeWidgetBounds,
                trayBounds));
    }

    private static LayoutRect ToRelativeTaskbarLayoutRect(
        Rect absoluteRect,
        RECT taskbarRect)
    {
        return new LayoutRect(
            absoluteRect.Left - taskbarRect.Left,
            absoluteRect.Top - taskbarRect.Top,
            absoluteRect.Width,
            absoluteRect.Height);
    }

    private void ResetTaskbarElementCaches()
    {
        _trayHandle = IntPtr.Zero;
        _widgetElement = null;
        _trayElement = null;
        _taskbarFrameElement = null;
        _pendingAutomationTasks.Clear();
    }

    private void ApplyLayoutPlan(
        TaskbarLayoutPlan plan,
        double dpiScale)
    {
        ApplyBackdropBounds(
            TaskbarBackgroundHost,
            GetBackdropBounds(plan),
            dpiScale);

        if (!plan.WidgetBounds.IsEmpty)
        {
            Canvas.SetLeft(Widget, plan.WidgetBounds.Left / dpiScale);
            Canvas.SetTop(Widget, plan.WidgetBounds.Top / dpiScale);
            Widget.Width = plan.WidgetBounds.Width / dpiScale;
            Widget.Height = plan.WidgetBounds.Height / dpiScale;
        }

        if (!plan.VisualizerBounds.IsEmpty)
        {
            Canvas.SetLeft(TaskbarVisualizer, plan.VisualizerBounds.Left / dpiScale);
            Canvas.SetTop(TaskbarVisualizer, plan.VisualizerBounds.Top / dpiScale);
            TaskbarVisualizer.Width = plan.VisualizerBounds.Width / dpiScale;
            TaskbarVisualizer.Height = plan.VisualizerBounds.Height / dpiScale;
        }
    }

    private static Rect GetBackdropBounds(TaskbarLayoutPlan plan)
    {
        if (plan.WidgetBounds.IsEmpty)
        {
            return ToRect(plan.VisualizerBounds);
        }

        if (plan.VisualizerBounds.IsEmpty)
        {
            return ToRect(plan.WidgetBounds);
        }

        return ToRect(plan.WidgetBounds.Union(plan.VisualizerBounds));
    }

    private static Rect ToRect(LayoutRect rect) =>
        rect.IsEmpty
            ? Rect.Empty
            : new Rect(rect.Left, rect.Top, rect.Width, rect.Height);

    private static void ApplyBackdropBounds(
        FrameworkElement backdropHost,
        Rect bounds,
        double dpiScale)
    {
        if (bounds.IsEmpty || dpiScale <= 0)
        {
            backdropHost.Visibility = Visibility.Collapsed;
            backdropHost.Width = 0;
            backdropHost.Height = 0;
            return;
        }

        Canvas.SetLeft(backdropHost, bounds.Left / dpiScale);
        Canvas.SetTop(backdropHost, bounds.Top / dpiScale);
        backdropHost.Width = bounds.Width / dpiScale;
        backdropHost.Height = bounds.Height / dpiScale;
        backdropHost.Visibility = Visibility.Visible;
    }

    #endregion

    #region UI Automation Tree Discovery & Query Engine

    private async Task<(bool, Rect)> GetTaskbarXamlElementRectAsync(
        IntPtr taskbarHandle,
        AutomationElement? elementCache,
        string elementName,
        Action<AutomationElement?> updateCache)
    {
        if (taskbarHandle == IntPtr.Zero)
        {
            return (false, Rect.Empty);
        }

        try
        {
            if (_lastSelectedMonitor != ViewModel.TaskbarWidgetSelectedMonitor)
            {
                updateCache(null);
                elementCache = null;
            }

            if (elementCache == null)
            {
                if (_pendingAutomationTasks.TryGetValue(elementName, out var pendingTask) && !pendingTask.IsCompleted)
                {
                    return (false, Rect.Empty);
                }

                AutomationElement? found = null;
                var findTask = Task.Run(() =>
                {
                    var root = AutomationElement.FromHandle(taskbarHandle);
                    found = root.FindFirst(
                        TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.AutomationIdProperty, elementName));
                });

                _pendingAutomationTasks[elementName] = findTask;

                if (!await WaitForCompletionAsync(findTask, TimeSpan.FromMilliseconds(1000)))
                {
                    Logger.Warn("Timeout querying taskbar XAML element: " + elementName);
                    return (false, Rect.Empty);
                }

                await findTask;

                elementCache = found;
                updateCache(found);
            }

            if (elementCache == null)
            {
                return (false, Rect.Empty);
            }

            try
            {
                if (_pendingAutomationTasks.TryGetValue(elementName, out var pendingTask) && !pendingTask.IsCompleted)
                {
                    updateCache(null);
                    return (false, Rect.Empty);
                }

                var cachedElement = elementCache;
                var boundsTask = Task.Run(() => cachedElement.Current.BoundingRectangle);
                _pendingAutomationTasks[elementName] = boundsTask;

                if (!await WaitForCompletionAsync(boundsTask, TimeSpan.FromMilliseconds(500)))
                {
                    Logger.Warn("Timeout getting bounds for taskbar XAML element: " + elementName);
                    updateCache(null);
                    return (false, Rect.Empty);
                }

                Rect elementRect = await boundsTask;

                if (elementRect == Rect.Empty)
                {
                    updateCache(null);
                    return (false, Rect.Empty);
                }

                return (true, elementRect);
            }
            catch (ElementNotAvailableException)
            {
                Logger.Warn("Taskbar XAML element became stale, resetting cache: " + elementName);
                updateCache(null);
                return (false, Rect.Empty);
            }
        }
        catch (COMException ex)
        {
            Logger.Warn(ex, "COM error retrieving taskbar XAML element Rect: " + elementName);
            updateCache(null);
            return (false, Rect.Empty);
        }
        catch (ElementNotAvailableException)
        {
            Logger.Warn("Taskbar XAML element not available, resetting cache: " + elementName);
            updateCache(null);
            return (false, Rect.Empty);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Error retrieving taskbar XAML element Rect: " + elementName);
            updateCache(null);
            return (false, Rect.Empty);
        }
    }

    private static async Task<bool> WaitForCompletionAsync(
        Task task,
        TimeSpan timeout)
    {
        Task completedTask =
            await Task.WhenAny(task, Task.Delay(timeout));

        return ReferenceEquals(completedTask, task);
    }

    #endregion

    #region XAML Element Rect Query Operations

    private Task<(bool, Rect)> GetTaskbarWidgetRectAsync(
        IntPtr taskbarHandle)
    {
        return GetTaskbarXamlElementRectAsync(
            taskbarHandle,
            _widgetElement,
            "WidgetsButton",
            e => _widgetElement = e);
    }

    private Task<(bool, Rect)> GetSystemTrayRectAsync(
        IntPtr taskbarHandle)
    {
        return GetTaskbarXamlElementRectAsync(
            taskbarHandle,
            _trayElement,
            "SystemTrayIcon",
            e => _trayElement = e);
    }

    private Task<(bool, Rect)> GetTaskbarFrameRectAsync(
        IntPtr taskbarHandle)
    {
        return GetTaskbarXamlElementRectAsync(
            taskbarHandle,
            _taskbarFrameElement,
            "TaskbarFrame",
            e => _taskbarFrameElement = e);
    }

    #endregion
}
