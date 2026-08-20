using System;
using System.Windows;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.ViewModels;
using Xunit;

namespace FluentFlyout.Tests;

public class WindowBlurHelperTests
{
    private class MainWindow : Window { }
    private class NextUpWindow : Window { }
    private class LockWindow : Window { }

    private void RunInSta(Action action)
    {
        var thread = new System.Threading.Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                throw new Exception("STA Thread Exception", ex);
            }
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    [Fact]
    public void IsAcrylicSupported_ReturnsTrueOnWindows10OrLater()
    {
        bool isSupported = WindowBlurHelper.IsAcrylicSupported;
        bool expected = Environment.OSVersion.Platform == PlatformID.Win32NT &&
                        Environment.OSVersion.Version.Major >= 10;
        Assert.Equal(expected, isSupported);
    }

    [Fact]
    public void ApplyWindowBackdrop_WithNullWindow_DoesNotThrow()
    {
        WindowBlurHelper.ApplyWindowBackdrop(null!, new UserSettings());
    }

    [Fact]
    public void ApplyWindowBackdrop_UnmanagedWindow_DisablesBlur()
    {
        RunInSta(() =>
        {
            var window = new Window();
            // Since window type is "Window", ShouldHaveAcrylicBlur is false.
            // It will call DisableBlur, which returns early because Handle is Zero.
            WindowBlurHelper.ApplyWindowBackdrop(window, new UserSettings());
        });
    }

    [Fact]
    public void ApplyWindowBackdrop_MainWindow_EnabledWithoutCrash()
    {
        RunInSta(() =>
        {
            var window = new MainWindow();
            var settings = new UserSettings { MediaFlyoutAcrylicWindowEnabled = true };

            // Premium features are always unlocked; ShouldHaveAcrylicBlur evaluates to true.
            // It resolves opacity, and calls EnableBlur.
            // Handle is Zero, so it returns safely.
            WindowBlurHelper.ApplyWindowBackdrop(window, settings);
        });
    }

    [Fact]
    public void ApplyWindowBackdrop_NextUpWindow_EnabledWithoutCrash()
    {
        RunInSta(() =>
        {
            var window = new NextUpWindow();
            var settings = new UserSettings
            {
                NextUpAcrylicWindowEnabled = true,
                AcrylicBlurOpacity = 150
            };

            WindowBlurHelper.ApplyWindowBackdrop(window, settings);
        });
    }

    [Fact]
    public void ApplyWindowBackdrop_LockWindow_EnabledWithoutCrash()
    {
        RunInSta(() =>
        {
            var window = new LockWindow();
            var settings = new UserSettings { LockKeysAcrylicWindowEnabled = true };

            WindowBlurHelper.ApplyWindowBackdrop(window, settings);
        });
    }
}
