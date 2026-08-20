// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Views.Pages;
using FluentFlyoutWPF.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF;

public partial class SettingsWindow : FluentWindow
{
    private readonly CancellationTokenSource _visualLifetime = new();
    public SettingsWindowViewModel ViewModel { get; }

    public SettingsWindow(SettingsWindowViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = ViewModel;
        SettingsWindowBounds fittedSize = ViewModel.WindowModel.CalculateInitialBounds(
            Width,
            Height,
            SystemParameters.WorkArea.Width,
            SystemParameters.WorkArea.Height);
        MinWidth = fittedSize.MinimumWidth;
        MinHeight = fittedSize.MinimumHeight;
        Width = fittedSize.Width;
        Height = fittedSize.Height;

        RootNavigation.SetCurrentValue(NavigationView.IsPaneOpenProperty, false);
        ViewModel.NavigationRequested += OnNavigationRequested;
        ViewModel.ThemeRefreshRequested += OnThemeRefreshRequested;
        PreviewMouseWheel += SettingsWindow_PreviewMouseWheel;
        SizeChanged += SettingsWindow_SizeChanged;
    }

    public void NavigateToSection(SettingsSection section)
    {
        ViewModel.NavigateToSection(section);
    }

    private async void SettingsWindow_Loaded(object sender, RoutedEventArgs e)
    {
        CancellationToken visualToken = _visualLifetime.Token;
        RootNavigation.IsPaneOpen = false;

        // wrkaround for WPF-UI NavigationView theme change bug:
        // force pane initialization by toggling it once to prevent width corruption on theme changes
        // not sure why this has to be done
        try
        {
            await Task.Delay(100, visualToken);
            RootNavigation.IsPaneOpen = true;
            await Task.Delay(10, visualToken);
            RootNavigation.IsPaneOpen = false;
        }
        catch (OperationCanceledException)
        {
            // Closing the window cancels the pending visual workaround.
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Settings visual initialization failed: {ex}");
        }

    }

    private void OnNavigationRequested(object? sender, SettingsNavigationRequest request)
    {
        RootNavigation.Navigate(SettingsHomePageResolver.ResolvePage(
            request.Section,
            request.PlaybackMode));
    }

    private async void OnThemeRefreshRequested(object? sender, EventArgs e)
    {
        CancellationToken visualToken = _visualLifetime.Token;
        try
        {
            await Dispatcher.InvokeAsync(async () =>
            {
                bool wasPaneOpen = RootNavigation.IsPaneOpen;
                await Task.Delay(100, visualToken);
                if (!IsLoaded)
                {
                    return;
                }

                RootNavigation.IsPaneOpen = !wasPaneOpen;
                await Task.Delay(10, visualToken);
                if (!IsLoaded)
                {
                    return;
                }

                RootNavigation.IsPaneOpen = wasPaneOpen;
                await Task.Delay(300, visualToken);
                if (IsLoaded)
                {
                    SettingsNavigationRequest request = ViewModel.CurrentNavigationRequest;
                    RootNavigation.Navigate(SettingsHomePageResolver.ResolvePage(
                        request.Section,
                        request.PlaybackMode));
                }
            }, System.Windows.Threading.DispatcherPriority.Loaded).Task.Unwrap();
        }
        catch (OperationCanceledException)
        {
            // The visual-only refresh is canceled when the window closes.
        }
        catch
        {
            // The visual tree may disappear while the theme transition is pending.
        }
    }

    private void SettingsWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _visualLifetime.Cancel();
        ViewModel.NavigationRequested -= OnNavigationRequested;
        ViewModel.ThemeRefreshRequested -= OnThemeRefreshRequested;
        PreviewMouseWheel -= SettingsWindow_PreviewMouseWheel;
        SizeChanged -= SettingsWindow_SizeChanged;
        _visualLifetime.Dispose();
    }

    private void ResetScrollPosition()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                RootNavigation.UpdateLayout();
                SyncCurrentPageScrollViewerViewport();
                var contentScrollViewer = FindCurrentPageScrollViewer();

                if (contentScrollViewer != null)
                {
                    contentScrollViewer.ScrollToVerticalOffset(0);
                }
            }
            catch
            {
                // Ignore a visual-tree race while navigation is replacing the page.
            }
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    // helper functions to traverse visual tree

    private static T? FindChildByName<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typedChild && typedChild.Name == name)
            {
                return typedChild;
            }

            var result = FindChildByName<T>(child, name);
            if (result != null)
            {
                return result;
            }
        }
        return null;
    }

    private static ScrollViewer? FindNamedPageScrollViewer(DependencyObject parent)
    {
        if (parent is FrameworkElement namedElement)
        {
            if (namedElement.Name == "PageScrollViewer" && namedElement is ScrollViewer namedScrollViewer)
            {
                return namedScrollViewer;
            }
        }

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            var result = FindNamedPageScrollViewer(child);
            if (result != null)
            {
                return result;
            }
        }
        return null;
    }

    private ScrollViewer? FindCurrentPageScrollViewer()
    {
        var frame = FindVisualChild<Frame>(RootNavigation);
        if (frame?.Content is DependencyObject page)
        {
            return FindNamedPageScrollViewer(page);
        }

        return FindNamedPageScrollViewer(RootNavigation);
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typedChild)
            {
                return typedChild;
            }

            var result = FindVisualChild<T>(child);
            if (result != null)
            {
                return result;
            }
        }
        return null;
    }

    private void SettingsWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        SyncCurrentPageScrollViewerViewport();
    }

    private void SettingsWindow_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled)
            return;

        if (e.OriginalSource is DependencyObject source &&
            (VisualTreeHelperEx.FindAncestor<Slider>(source) != null ||
             VisualTreeHelperEx.FindAncestor<ComboBox>(source) != null ||
             VisualTreeHelperEx.FindAncestor<ScrollBar>(source) != null ||
             VisualTreeHelperEx.FindAncestor<ListBox>(source) != null))
        {
            return;
        }

        var scrollViewer = FindCurrentPageScrollViewer();
        if (scrollViewer == null)
            return;

        if (scrollViewer.ScrollableHeight <= 0 && scrollViewer.ComputedVerticalScrollBarVisibility != Visibility.Visible)
            return;

        double targetOffset = SettingsWindowModel.CalculateScrollOffset(
            scrollViewer.VerticalOffset,
            e.Delta,
            scrollViewer.ScrollableHeight);
        scrollViewer.ScrollToVerticalOffset(targetOffset);
        e.Handled = true;
    }

    private void SyncCurrentPageScrollViewerViewport()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                RootNavigation.UpdateLayout();

                var frame = FindVisualChild<Frame>(RootNavigation);
                var scrollViewer = FindCurrentPageScrollViewer();
                if (frame == null || scrollViewer == null)
                    return;

                double viewportHeight = SettingsWindowModel.CalculateViewportHeight(frame.ActualHeight);
                if (!double.IsNaN(viewportHeight) && viewportHeight > 0)
                {
                    scrollViewer.Height = viewportHeight;
                }
            }
            catch
            {
                // Ignore a visual-tree race while the window is closing or navigating.
            }
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void RootNavigation_OnNavigated(object sender, NavigatedEventArgs e)
    {
        Type? pageType = e.Page?.GetType();
        if (pageType is not null)
        {
            ViewModel.AcceptNavigatedSection(SettingsHomePageResolver.ResolveSection(pageType));
        }

        SyncCurrentPageScrollViewerViewport();
        ResetScrollPosition();
    }

}
