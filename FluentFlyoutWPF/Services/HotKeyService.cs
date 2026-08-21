using FluentFlyoutWPF.Helpers;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FluentFlyoutWPF.Services;

#region HotKey Event Arguments

public sealed class HotKeyEventArgs : EventArgs
{
    public int VkCode { get; }
    public bool IsKeyDown { get; }

    public HotKeyEventArgs(
        int vkCode,
        bool isKeyDown)
    {
        VkCode = vkCode;
        IsKeyDown = isKeyDown;
    }
}

#endregion

#region HotKey Service Implementation

public sealed class HotKeyService : IDisposable
{
    #region Win32 Hook State & Events

    private IntPtr _hookId = IntPtr.Zero;
    private readonly NativeMethods.LowLevelKeyboardProc _hookProc;
    private bool _isDisposed;

    public event EventHandler<HotKeyEventArgs>? HotKeyPressed;

    #endregion

    #region Constructor & Hook Registration

    public HotKeyService()
    {
        _hookProc = HookCallback;
        _hookId = SetHook(_hookProc);
    }

    private static IntPtr SetHook(
        NativeMethods.LowLevelKeyboardProc proc)
    {
        using Process curProcess = Process.GetCurrentProcess();
        using ProcessModule? curModule = curProcess.MainModule;

        return NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_KEYBOARD_LL,
            proc,
            NativeMethods.GetModuleHandle(curModule?.ModuleName ?? "FluentFlyout"),
            0);
    }

    #endregion

    #region Hook Callback & Message Interception

    private IntPtr HookCallback(
        int nCode,
        IntPtr wParam,
        IntPtr lParam)
    {
        if (nCode >= 0)
        {
            bool isKeyDown =
                wParam == (IntPtr)NativeMethods.WM_KEYDOWN;

            bool isKeyUp =
                wParam == (IntPtr)NativeMethods.WM_KEYUP;

            if (isKeyDown || isKeyUp)
            {
                int vkCode = Marshal.ReadInt32(lParam);

                HotKeyPressed?.Invoke(
                    this,
                    new HotKeyEventArgs(vkCode, isKeyDown));
            }
        }

        return NativeMethods.CallNextHookEx(
            _hookId,
            nCode,
            wParam,
            lParam);
    }

    #endregion

    #region Service Disposal

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;

        if (_hookId != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }

        GC.SuppressFinalize(this);
    }

    #endregion
}

#endregion
