using FluentFlyoutWPF;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Helpers.Utils;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using static FluentFlyoutWPF.Helpers.Native.NativeMethods;

namespace FluentFlyoutWPF.Views.Windows;

/// <summary>
/// Interaction logic for TaskbarWindow.xaml
/// </summary>
public partial class TaskbarWindow : Window, ITaskbarWindowHost
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private IntPtr _trayHandle;
    private AutomationElement? _widgetElement;
    private AutomationElement? _trayElement;
    private AutomationElement? _taskbarFrameElement;
    private int _lastSelectedMonitor = -1;
    private bool _positionUpdateInProgress;
    private readonly ConcurrentDictionary<string, Task> _pendingAutomationTasks = new();
    
    public TaskbarWindowViewModel ViewModel { get; private set; } = null!;

    public TaskbarWindow(
        TaskbarWindowViewModel viewModel,
        IAudioSpectrumSource spectrumSource,
        IAlchemyFrameScheduler frameScheduler) : this()
    {
        ViewModel = viewModel;
        WindowHelper.SetNoActivate(this);
        WindowHelper.SetTopmost(this);

        MediaBackdropBehavior.SetSpectrumSource(TaskbarBackgroundImage, spectrumSource);
        MediaBackdropBehavior.SetFrameScheduler(TaskbarBackgroundImage, frameScheduler);
        MediaBackdropBehavior.SetSpectrumSource(this, spectrumSource);
        MediaBackdropBehavior.SetFrameScheduler(this, frameScheduler);

        // Set DataContext for bindings
        DataContext = ViewModel;
    }

    public bool HasThreadAccess() => Dispatcher.CheckAccess();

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
        ViewModel.Widget.UpdateProgress(currentSeconds, totalSeconds);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromDependencyObject(this) is HwndSource source)
        {
            source.AddHook(WindowProc);
        }
    }

    private static IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Some interface mods may collect information from all windows associated with the taskbar,
        // causing the widget and the entire taskbar to freeze.
        // For example, Nilesoft Shell and "Click on empty taskbar space" from Windhawk.
        // Therefore, we are preventing the propagation of this message.
        // Also prevents the widget from blocking taskbar's message processing, which is another source of freezes.
        switch (msg)
        {
            case 0x003D: // WM_GETOBJECT (Sent by Microsoft UI Automation to obtain information about an accessible object contained in a server application)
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

    private void Window_Loaded(object sender, RoutedEventArgs e)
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

    private void ViewModelOnPositionRefreshRequested(object? sender, EventArgs e)
    {
        _ = Dispatcher.InvokeAsync(UpdatePositionAsync);
    }

    private void ViewModelOnThemeRefreshRequested(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            RefreshTaskbarBackdrops();
        });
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

    private IntPtr GetSelectedTaskbarHandle(out bool isMainTaskbarSelected)
    {
        string selectedMonitorDeviceId = ViewModel.SelectedMonitorDeviceId;
        isMainTaskbarSelected = true;

        // Get the main taskbar and check if it is on the selected monitor.
        var mainHwnd = FindWindow("Shell_TrayWnd", null);
        if (MonitorUtil.GetMonitor(mainHwnd).deviceId == selectedMonitorDeviceId)
            return mainHwnd;

        if (ViewModel.MonitorCount == 1)
            return mainHwnd;

        isMainTaskbarSelected = false;
        if (ViewModel.MonitorCount == 2)
        {
            var hwnd = FindWindow("Shell_SecondaryTrayWnd", null);
            if (MonitorUtil.GetMonitor(hwnd).deviceId == selectedMonitorDeviceId)
            {
                return hwnd;
            }
            else
            {
                isMainTaskbarSelected = true;
                return mainHwnd;
            }
        }

        // If there are more than two monitors, we will need to enumerate all existing windows
        // to find all Shell_SecondaryTrayWnd among them.

        IntPtr secondHwnd = IntPtr.Zero;
        StringBuilder className = new(256); // 256 is the maximum class name length
        IntPtr checkWindowClass(IntPtr wnd)
        {
            var len = GetClassName(wnd, className, className.Capacity);
            if (className.ToString() == "Shell_SecondaryTrayWnd")
            {
                if (MonitorUtil.GetMonitor(wnd).deviceId == selectedMonitorDeviceId)
                {
                    return wnd;
                }
            }
            return IntPtr.Zero;
        }

        // Get the threadId of the main taskbar and check all windows created in the same thread.
        // This is very fast, but in some cases Shell_TrayWnd and other Shell_SecondaryTrayWnd's may be created in different threads.
        // Actually, I couldn't achieve that kind of behavior.
        if (mainHwnd != IntPtr.Zero)
        {
            uint threadId = GetWindowThreadProcessId(mainHwnd, IntPtr.Zero);
            EnumThreadWindows(threadId, (wnd, param) =>
            {
                secondHwnd = checkWindowClass(wnd);
                if (secondHwnd != IntPtr.Zero)
                    return false; // stop

                return true;
            }, IntPtr.Zero);

            if (secondHwnd != IntPtr.Zero)
                return secondHwnd;
        }

        // If for some reason the taskbars were created in different threads or simply could not be found,
        // we try to find them among all existing windows.
        EnumWindows((wnd, param) =>
        {
            secondHwnd = checkWindowClass(wnd);
            if (secondHwnd != IntPtr.Zero)
                return false; // stop

            return true;
        }, IntPtr.Zero);

        if (secondHwnd != IntPtr.Zero)
            return secondHwnd;

        // Logger.Debug($"No taskbar found on the selected monitor. Using the main taskbar.");
        isMainTaskbarSelected = true;
        return mainHwnd;
    }

    private void SetupWindow()
    {
        try
        {
            var interop = new WindowInteropHelper(this);
            IntPtr taskbarWindowHandle = interop.Handle;

            //Background = _hitTestTransparent; // ensures that non-content areas also trigger MouseEnter event

            IntPtr taskbarHandle = GetSelectedTaskbarHandle(out bool isMainTaskbarSelected);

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

            _ = CalculateAndSetPositionAsync(taskbarHandle, taskbarWindowHandle, isMainTaskbarSelected);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Taskbar Widget error during setup");
        }
    }

    private void UpdateWindowRegion(IntPtr windowHandle, params Rect[] rects)
    {
        IntPtr rgn = CreateRectRgn(0, 0, 0, 0);
        foreach (var r in rects)
        {
            // make sure rect is not empty - happens when setting elements to collapsed
            if (r == Rect.Empty)
                continue;

            IntPtr newRgn = CreateRectRgn((int)r.Left, (int)r.Top, (int)r.Right, (int)r.Bottom);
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
            Logger.Error($"Taskbar Widget error during SetWindowRgn.");
            goto on_error;
        }

        // Simple debugging to display the window region:
#if false
        var whiteRect = WidgetCanvas.Children.Cast<FrameworkElement>().FirstOrDefault(e => e.Name == "test_border");
        if (whiteRect == null)
        {
            whiteRect = new System.Windows.Shapes.Rectangle() { Name = "test_border", Width = 20000, Height = 20000, Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Black) };
            WidgetCanvas.Children.Add(whiteRect);
            Canvas.SetLeft(whiteRect, -10000);
            Canvas.SetTop(whiteRect, -10000);
        }
#endif

        return;

    on_error:

        // All regions that were not sent without errors to SetWindowRgn must be destroyed manually
        DeleteObject(rgn);
        if (SetWindowRgn(windowHandle, IntPtr.Zero, true) == 0)
            Logger.Error("Taskbar Widget error during window region reset.");
    }

    private void UpdatePosition()
    {
        _ = UpdatePositionAsync();
    }

    private async Task UpdatePositionAsync()
    {
        if (ViewModel.IsExplorerRestarting)
        {
            // Explorer is restarting -- do NOTHING
            return;
        }

        if (!ViewModel.TaskbarWidgetEnabled)
            return;

        try
        {
            var interop = new WindowInteropHelper(this);
            IntPtr taskbarHandle = GetSelectedTaskbarHandle(out bool isMainTaskbarSelected);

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

            // If the Taskbar was not found during initialization or another taskbar was selected,
            // then we need to set the Taskbar as the Parent here.
            if (GetParent(interop.Handle) != taskbarHandle && taskbarHandle != IntPtr.Zero)
            {
                SetParent(interop.Handle, taskbarHandle);
            }

            if (taskbarHandle != IntPtr.Zero && interop.Handle != IntPtr.Zero)
            {
                await CalculateAndSetPositionAsync(taskbarHandle, interop.Handle, isMainTaskbarSelected);
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Taskbar Widget error during position update");
        }
    }

    private async Task CalculateAndSetPositionAsync(IntPtr taskbarHandle, IntPtr taskbarWindowHandle, bool isMainTaskbarSelected)
    {
        // Prevent overlapping updates - if a previous update is still running
        // (e.g. waiting for an automation query timeout), skip this tick.
        if (_positionUpdateInProgress)
            return;
        _positionUpdateInProgress = true;

        try
        {
            // get DPI scaling
            double dpiScale = GetDpiForWindow(taskbarHandle) / 96.0;

            // Guard against invalid DPI (e.g. during explorer restart when handle is stale)
            if (dpiScale <= 0)
                return;

            if (_lastSelectedMonitor != ViewModel.TaskbarWidgetSelectedMonitor)
            {
                ResetTaskbarElementCaches();
            }

            // Get Taskbar dimensions
            RECT taskbarRect;

            // first, try to find the Taskbar.TaskbarFrame element in the XAML
            // this should give us the actual bounds of the taskbar, excluding invisible margins on some Windows configurations
            (bool success, Rect result) = await GetTaskbarFrameRectAsync(taskbarHandle);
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
                // fallback to GetWindowRect if we fail to get the frame bounds for some reason
                GetWindowRect(taskbarHandle, out taskbarRect);
            }

            int taskbarHeight = taskbarRect.Bottom - taskbarRect.Top;
            int taskbarWidth = taskbarRect.Right - taskbarRect.Left;

            int containerWidth = taskbarWidth;
            int containerHeight = taskbarHeight;

            // Following SetWindowPos will set the position relative to the parent window,
            // so those coordinates need to be converted.
            POINT containerPos = new() { X = taskbarRect.Left, Y = taskbarRect.Top };
            ScreenToClient(taskbarHandle, ref containerPos);

            // Apply using SetWindowPos (Bypassing WPF layout engine)
            SetWindowPos(taskbarWindowHandle, 0,
                     containerPos.X, containerPos.Y,
                     containerWidth, containerHeight,
                     SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS | SWP_SHOWWINDOW);

            TaskbarLayoutPlan layoutPlan = await CreateLayoutPlanAsync(
                taskbarHandle,
                taskbarRect,
                dpiScale,
                isMainTaskbarSelected);
            ApplyLayoutPlan(layoutPlan, dpiScale);
            UpdateWindowRegion(
                taskbarWindowHandle,
                ToRect(layoutPlan.WidgetBounds),
                ToRect(layoutPlan.VisualizerBounds));

            _lastSelectedMonitor = ViewModel.TaskbarWidgetSelectedMonitor;
        }
        finally
        {
            _positionUpdateInProgress = false;
        }
    }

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
            (bool foundWidget, Rect widgetRect) = await GetTaskbarWidgetRectAsync(taskbarHandle);
            if (foundWidget)
            {
                nativeWidgetBounds = ToRelativeTaskbarLayoutRect(widgetRect, taskbarRect);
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
                (bool foundTray, Rect secondaryTrayRect) = await GetSystemTrayRectAsync(taskbarHandle);
                if (foundTray)
                {
                    trayBounds = ToRelativeTaskbarLayoutRect(secondaryTrayRect, taskbarRect);
                }
            }
            else
            {
                if (_trayHandle == IntPtr.Zero ||
                    _lastSelectedMonitor != ViewModel.TaskbarWidgetSelectedMonitor)
                {
                    _trayHandle = FindWindowEx(taskbarHandle, IntPtr.Zero, "TrayNotifyWnd", null);
                }

                if (_trayHandle != IntPtr.Zero)
                {
                    GetWindowRect(_trayHandle, out RECT trayRect);
                    trayBounds = ToRelativeTaskbarLayoutRect(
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

        var (logicalWidth, logicalHeight) = Widget.CalculateSize(dpiScale);
        return ViewModel.CalculateLayout(new TaskbarLayoutInput(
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

    private static LayoutRect ToRelativeTaskbarLayoutRect(Rect absoluteRect, RECT taskbarRect)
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

    private void ApplyLayoutPlan(TaskbarLayoutPlan plan, double dpiScale)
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

    private static Rect ToRect(LayoutRect rect) => rect.IsEmpty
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

    private void RefreshTaskbarBackdrops()
    {
        MediaBackdropBehavior.Refresh(TaskbarBackgroundImage);
    }

    private void ViewModelOnVisibilityRequested(object? sender, bool isVisible)
    {
        _ = Dispatcher.InvokeAsync(() =>
        {
            Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        });
    }

    private async Task<(bool, Rect)> GetTaskbarXamlElementRectAsync(IntPtr taskbarHandle, AutomationElement? elementCache, string elementName, Action<AutomationElement?> updateCache)
    {
        if (taskbarHandle == IntPtr.Zero)
            return (false, Rect.Empty);

        try
        {
            // reset if monitor changed
            if (_lastSelectedMonitor != ViewModel.TaskbarWidgetSelectedMonitor)
            {
                updateCache(null);
                elementCache = null;
            }

            // find widget in XAML
            if (elementCache == null)
            {
                if (_pendingAutomationTasks.TryGetValue(elementName, out var pendingTask) && !pendingTask.IsCompleted)
                    return (false, Rect.Empty);

                AutomationElement? found = null;
                var findTask = Task.Run(() =>
                {
                    var root = AutomationElement.FromHandle(taskbarHandle);
                    found = root.FindFirst(TreeScope.Descendants,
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

            if (elementCache == null) // widget most likely disabled
                return (false, Rect.Empty);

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

                if (elementRect == Rect.Empty) // widget shown before but most likely disabled now
                {
                    updateCache(null); // reset cache
                    return (false, Rect.Empty);
                }

                return (true, elementRect);
            }
            catch (ElementNotAvailableException)
            {
                // element became stale, reset cache
                Logger.Warn("Taskbar XAML element became stale, resetting cache: " + elementName);
                updateCache(null);
                return (false, Rect.Empty);
            }
        }
        catch (COMException ex)
        {
            Logger.Warn(ex, "COM error retrieving taskbar XAML element Rect: " + elementName);
            updateCache(null); // reset cache on error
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
            updateCache(null); // reset cache on error
            return (false, Rect.Empty);
        }
    }

    private static async Task<bool> WaitForCompletionAsync(Task task, TimeSpan timeout)
    {
        Task completedTask = await Task.WhenAny(task, Task.Delay(timeout));
        return ReferenceEquals(completedTask, task);
    }

    private Task<(bool, Rect)> GetTaskbarWidgetRectAsync(IntPtr taskbarHandle)
    {
        return GetTaskbarXamlElementRectAsync(taskbarHandle, _widgetElement, "WidgetsButton", (e) => _widgetElement = e);
    }

    private Task<(bool, Rect)> GetSystemTrayRectAsync(IntPtr taskbarHandle)
    {
        return GetTaskbarXamlElementRectAsync(taskbarHandle, _trayElement, "SystemTrayIcon", (e) => _trayElement = e);
    }

    private Task<(bool, Rect)> GetTaskbarFrameRectAsync(IntPtr taskbarHandle)
    {
        return GetTaskbarXamlElementRectAsync(taskbarHandle, _taskbarFrameElement, "TaskbarFrame", (e) => _taskbarFrameElement = e);
    }
}
