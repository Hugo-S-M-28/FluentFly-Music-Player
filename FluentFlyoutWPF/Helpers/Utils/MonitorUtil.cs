// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyoutWPF.Helpers;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using static FluentFlyoutWPF.Helpers.Native.NativeMethods;

namespace FluentFlyoutWPF.Helpers.Utils;

public static class MonitorUtil
{
    #region Monitor Data Model

    public struct MonitorInfo
    {
        public Rect monitorArea;
        public Rect workArea;
        public bool isPrimary;
        public uint dpiX;
        public uint dpiY;
        public string deviceId;
        public string deviceName;
    }

    #endregion

    #region Monitor Enumeration & Selection API

    public static MonitorInfo GetSelectedMonitor(int index = 0)
    {
        var monitors = GetMonitors();
        return monitors[Math.Clamp(index, 0, monitors.Count - 1)];
    }

    public static MonitorInfo GetMonitor(IntPtr hwnd, MonitorFromWindowFlags flag = MonitorFromWindowFlags.DEFAULTTONEAREST)
    {
        var hMonitor = MonitorFromWindow(hwnd, (int)flag);
        return GetMonitorInfoInternal(hMonitor);
    }

    public static MonitorInfo GetMonitor(Window window, MonitorFromWindowFlags flag = MonitorFromWindowFlags.DEFAULTTONEAREST)
    {
        return GetMonitor(new WindowInteropHelper(window).Handle, flag);
    }

    public static IReadOnlyList<MonitorInfo> GetMonitors()
    {
        List<MonitorInfo> result = [];

        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
            (hMonitor, _, ref _, _) =>
            {
                result.Add(GetMonitorInfoInternal(hMonitor));
                return true;
            },
            IntPtr.Zero
        );

        return result
            .OrderByDescending(m => m.isPrimary)
            .ThenBy(m => m.monitorArea.Left)
            .ToList();
    }

    #endregion

    #region Win32 Monitor Information Query Engine

    private static MonitorInfo GetMonitorInfoInternal(IntPtr hMonitor)
    {
        var info = new NativeMethods.MONITORINFOEX();
        info.cbSize = Marshal.SizeOf<NativeMethods.MONITORINFOEX>();

        if (GetMonitorInfo(hMonitor, ref info))
        {
            MonitorInfo new_info = new MonitorInfo
            {
                monitorArea = new Rect(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right - info.rcMonitor.Left, info.rcMonitor.Bottom - info.rcMonitor.Top),
                workArea = new Rect(info.rcWork.Left, info.rcWork.Top, info.rcWork.Right - info.rcWork.Left, info.rcWork.Bottom - info.rcWork.Top),
                isPrimary = (info.dwFlags & MONITORINFOF_PRIMARY) != 0,
                deviceId = info.szDevice,
                deviceName = GetMonitorFriendlyName(info.szDevice)
            };

            if (GetDpiForMonitor(hMonitor, MonitorDpiType.MDT_EFFECTIVE_DPI, out uint dpiX, out uint dpiY) == S_OK)
            {
                new_info.dpiX = dpiX;
                new_info.dpiY = dpiY;
            }
            else
            {
                new_info.dpiX = 96;
                new_info.dpiY = 96;
            }

            return new_info;
        }

        return new MonitorInfo();  // Defaults will be empty/null strings for new fields
    }

    private static string GetMonitorFriendlyName(string deviceId)
    {
        var displayDevice = new NativeMethods.DISPLAY_DEVICE
        {
            cb = Marshal.SizeOf<NativeMethods.DISPLAY_DEVICE>()
        };

        //Enumurate all display devices to find display given by deviceId
        if (EnumDisplayDevices(deviceId, 0, ref displayDevice, 0))
        {
            return displayDevice.DeviceString.Trim(); // "Eg: Dell U2720Q"
        }
        return "Unknown Monitor";
    }

    #endregion

    #region Contextual Monitor Resolution (Cursor & Foreground Focus)

    public static MonitorInfo GetMonitorWithCursor()
    {
        bool gotCursorPos = GetCursorPos(out POINT cursorPos);
        if (gotCursorPos)
        {
            // Find monitor containing cursor position
            IntPtr hMonitor = MonitorFromPoint(cursorPos, MonitorFromWindowFlags.DEFAULTTONEAREST);
            // Return monitor info
            return GetMonitorInfoInternal(hMonitor);
        }

        // Fallback: use primary monitor if available, otherwise first monitor
        var monitors = GetMonitors();
        if (monitors.Count > 0)
        {
            foreach (var monitor in monitors)
            {
                if (monitor.isPrimary)
                {
                    return monitor;
                }
            }
            // No primary flagged; return first monitor
            return monitors[0];
        }
        // As a last resort, return default monitor info
        return default;
    }

    public static MonitorInfo GetMonitorWithFocusedWindow()
    {
        IntPtr foregroundWindow = GetForegroundWindow();
        if (foregroundWindow != IntPtr.Zero)
        {
            return GetMonitor(foregroundWindow, MonitorFromWindowFlags.DEFAULTTONEAREST);
        }

        // Fallback to cursor monitor if no focused window
        return GetMonitorWithCursor();
    }

    #endregion
}
