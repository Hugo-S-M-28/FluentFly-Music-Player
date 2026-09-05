using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using FluentFlyoutWPF.ViewModels;
using Wpf.Ui.Appearance;
using static FluentFlyoutWPF.Helpers.Native.NativeMethods;

namespace FluentFlyoutWPF.Helpers.Native;

public static class WindowBlurHelper
{
    #region Acrylic Compatibility & Support State

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private static bool? _isAcrylicSupported;
    private static bool _acrylicFailedInSession = false;
    private static readonly Dictionary<IntPtr, Window> _activeAcrylicWindows = new();

    public static string? LastAcrylicFailureMessage { get; private set; }
    public static event EventHandler? AcrylicSupportChanged;

    public static bool IsAcrylicSupported
    {
        get
        {
            if (_acrylicFailedInSession)
            {
                return false;
            }

            if (!_isAcrylicSupported.HasValue)
            {
                try
                {
                    _isAcrylicSupported = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 16299);
                }
                catch
                {
                    _isAcrylicSupported = false;
                }
            }
            return _isAcrylicSupported.Value;
        }
    }

    #endregion

    #region Managed Window Tracking

    private static void TrackAcrylicWindow(IntPtr hwnd, Window window)
    {
        if (!_activeAcrylicWindows.ContainsKey(hwnd))
        {
            _activeAcrylicWindows[hwnd] = window;
            window.Closed -= Window_Closed;
            window.Closed += Window_Closed;
        }
    }

    private static void UntrackAcrylicWindow(IntPtr hwnd)
    {
        if (_activeAcrylicWindows.Remove(hwnd, out var window))
        {
            window.Closed -= Window_Closed;
        }
    }

    private static void Window_Closed(object? sender, EventArgs e)
    {
        if (sender is Window window)
        {
            window.Closed -= Window_Closed;
            var match = _activeAcrylicWindows.FirstOrDefault(x => x.Value == window);
            if (match.Key != IntPtr.Zero)
            {
                _activeAcrylicWindows.Remove(match.Key);
            }
        }
    }

    #endregion

    #region Acrylic Blur Application & Composition Attribute

    public static void ApplyWindowBackdrop(
        Window window,
        UserSettings settings,
        int? mediaBackdropPreset = null)
    {
        if (window == null)
        {
            return;
        }

        if (ShouldHaveAcrylicBlur(window, settings))
        {
            int preset = 0;
            if (mediaBackdropPreset.HasValue)
            {
                preset = mediaBackdropPreset.Value;
            }
            else if (window.GetType().Name == "MainWindow")
            {
                preset = settings.MediaFlyoutBackgroundBlur;
            }

            uint opacity = 175;
            if (settings.IsPremiumUnlocked)
            {
                opacity = settings.AcrylicBlurOpacity;
            }
            else
            {
                if (preset == 1 || preset == 2)
                {
                    opacity = 70;
                }
                else
                {
                    opacity = 175;
                }
            }
            opacity = Math.Clamp(opacity, 0u, 255u);

            uint color = ResolveBlurBackgroundColor();
            EnableBlur(window, opacity, color);
        }
        else
        {
            DisableBlur(window);
        }
    }

    public static void RefreshAllWindowBackdrops(UserSettings settings)
    {
        if (Application.Current == null)
        {
            return;
        }

        foreach (Window window in Application.Current.Windows)
        {
            if (window == null || !IsManagedBackdropWindow(window) || !window.IsLoaded || !window.IsVisible)
            {
                continue;
            }

            ApplyWindowBackdrop(window, settings);
        }
    }

    public static void EnableBlur(Window window, uint blurOpacity = 175, uint blurBackgroundColor = 0x000000)
    {
        if (window == null) return;
        if (!IsAcrylicSupported)
        {
            DisableBlur(window);
            return;
        }

        var windowHelper = new WindowInteropHelper(window);
        if (windowHelper.Handle == IntPtr.Zero)
        {
            return;
        }

        IntPtr accentPtr = IntPtr.Zero;
        try
        {
            var accent = new AccentPolicy
            {
                AccentState = AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
                GradientColor = (blurOpacity << 24) | (blurBackgroundColor & 0xFFFFFF)
            };

            var accentStructSize = Marshal.SizeOf(accent);
            accentPtr = Marshal.AllocHGlobal(accentStructSize);
            Marshal.StructureToPtr(accent, accentPtr, false);

            var data = new WindowCompositionAttributeData
            {
                Attribute = WindowCompositionAttribute.WCA_ACCENT_POLICY,
                SizeOfData = accentStructSize,
                Data = accentPtr
            };

            int result = SetWindowCompositionAttribute(windowHelper.Handle, ref data);
            if (result == 0)
            {
                throw new COMException("SetWindowCompositionAttribute returned 0");
            }

            TrackAcrylicWindow(windowHelper.Handle, window);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to enable acrylic blur for window {WindowName}", window.GetType().Name);
            _acrylicFailedInSession = true;
            LastAcrylicFailureMessage = ex.Message;
            AcrylicSupportChanged?.Invoke(null, EventArgs.Empty);

            DisableBlur(window);
        }
        finally
        {
            if (accentPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(accentPtr);
            }
        }
    }

    public static void DisableBlur(Window window)
    {
        if (window == null) return;
        var windowHelper = new WindowInteropHelper(window);
        if (windowHelper.Handle == IntPtr.Zero) return;

        IntPtr accentPtr = IntPtr.Zero;
        try
        {
            var accent = new AccentPolicy
            {
                AccentState = AccentState.ACCENT_DISABLED
            };

            var accentStructSize = Marshal.SizeOf(accent);
            accentPtr = Marshal.AllocHGlobal(accentStructSize);
            Marshal.StructureToPtr(accent, accentPtr, false);

            var data = new WindowCompositionAttributeData
            {
                Attribute = WindowCompositionAttribute.WCA_ACCENT_POLICY,
                SizeOfData = accentStructSize,
                Data = accentPtr
            };

            SetWindowCompositionAttribute(windowHelper.Handle, ref data);
            
            UntrackAcrylicWindow(windowHelper.Handle);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to disable acrylic blur for window {WindowName}", window.GetType().Name);
        }
        finally
        {
            if (accentPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(accentPtr);
            }
        }
    }

    public static void AdjustBlurOpacityForAllWindows(
        UserSettings settings,
        uint newBlurOpacity)
    {
        if (!settings.IsPremiumUnlocked) return;
        RefreshAllWindowBackdrops(settings);
    }

    #endregion

    #region Window Resolution & Theme Color Resolver

    private static bool ShouldHaveAcrylicBlur(Window window, UserSettings settings)
    {
        var windowType = window.GetType().Name;

        return windowType switch
        {
            "MainWindow" => settings.MediaFlyoutAcrylicWindowEnabled,
            "NextUpWindow" => settings.NextUpAcrylicWindowEnabled,
            "LockWindow" => settings.LockKeysAcrylicWindowEnabled,
            _ => false
        };
    }

    private static bool IsManagedBackdropWindow(Window window)
    {
        return window.GetType().Name switch
        {
            "MainWindow" or "NextUpWindow" or "LockWindow" => true,
            _ => false
        };
    }

    private static uint ResolveBlurBackgroundColor()
    {
        var currentTheme = ApplicationThemeManager.GetAppTheme();
        return currentTheme == ApplicationTheme.Light ? 0xFFFFFFu : 0x000000u;
    }

    #endregion
}

public static class WindowHelper
{
    #region Win32 Window Positioning & Topmost Operations

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    public static void SetTopmost(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public static void SetVisibility(Window window, bool visible)
    {
        var handle = new WindowInteropHelper(window).Handle;
        SetWindowPos(handle, 0, 0, 0, 0, 0, (uint)(SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | (visible ? SWP_SHOWWINDOW : SWP_HIDEWINDOW)));
    }

    public static Rect GetPlacement(Window window)
    {
        var wp = new NativeMethods.WINDOWPLACEMENT { length = Marshal.SizeOf<NativeMethods.WINDOWPLACEMENT>() };
        var handle = new WindowInteropHelper(window).Handle;
        GetWindowPlacement(handle, ref wp);

        return new Rect(wp.rcNormalPosition.Left, wp.rcNormalPosition.Top, 
            wp.rcNormalPosition.Right - wp.rcNormalPosition.Left, 
            wp.rcNormalPosition.Bottom - wp.rcNormalPosition.Top);
    }

    public static void SetPosition(Window window, double x, double y, bool async = false)
    {
        var handle = new WindowInteropHelper(window).Handle;
        uint flags = SWP_NOSIZE | SWP_NOZORDER | (async ? SWP_ASYNCWINDOWPOS : (uint)0);
        bool result = SetWindowPos(handle, 0, (int)x, (int)y, 0, 0, flags);

        if (!result)
        {
            int error = Marshal.GetLastWin32Error();
            Logger.Warn($"SetPosition failed for '{window.GetType().Name}' (HWND=0x{handle.ToInt64():X}, X={x}, Y={y}, Flags=0x{flags:X}), Win32Error={error}");
        }
    }

    #endregion

    #region Win32 Window Activation & Extended Style Policies

    public static void SetNoActivate(Window window)
    {
        window.SourceInitialized += (sender, e) =>
        {
            var helper = new WindowInteropHelper(window);
            int currentStyle = GetWindowLong(helper.Handle, GWL_EXSTYLE);
            if (currentStyle == 0 && Marshal.GetLastWin32Error() != 0)
            {
                Logger.Warn($"GetWindowLong failed for '{window.GetType().Name}', Win32Error={Marshal.GetLastWin32Error()}");
                return;
            }
            SetWindowLong(helper.Handle, GWL_EXSTYLE, currentStyle | WS_EX_NOACTIVATE);
        };
    }

    #endregion
}

internal class FullscreenDetector
{
    #region DirectX Fullscreen Detection

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    public static bool IsFullscreenApplicationRunning(bool disableIfFullscreen)
    {
        if (!disableIfFullscreen) return false;
        try
        {
            QUERY_USER_NOTIFICATION_STATE state;
            int result = SHQueryUserNotificationState(out state);

            if (result != 0)
            {
                throw new Exception($"SHQueryUserNotificationState failed with error code: {result}");
            }

            bool isFullscreen = state == QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN;
            if (isFullscreen) Logger.Debug("Fullscreen application detected, flyout will be suppressed.");
            return isFullscreen;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Error detecting fullscreen state");
            return false;
        }
    }

    #endregion
}
