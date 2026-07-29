// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyout.Classes;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Pages;
using FluentFlyoutWPF.ViewModels;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF;

public partial class SettingsWindow : FluentWindow
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private CancellationTokenSource? _visualWorkCts;
    private bool _viewModelEventsAttached;
    private bool _isClosing;

    public SettingsWindowViewModel ViewModel { get; }

    public SettingsWindow(SettingsWindowViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = ViewModel;
        Size fittedSize = ResponsiveLayoutMetrics.FitWindowToWorkArea(
            Width,
            Height,
            SystemParameters.WorkArea.Width,
            SystemParameters.WorkArea.Height);
        MinWidth = Math.Min(MinWidth, fittedSize.Width);
        MinHeight = Math.Min(MinHeight, fittedSize.Height);
        Width = fittedSize.Width;
        Height = fittedSize.Height;

        RootNavigation.SetCurrentValue(NavigationView.IsPaneOpenProperty, false);
        PreviewMouseWheel += SettingsWindow_PreviewMouseWheel;
        SizeChanged += SettingsWindow_SizeChanged;
    }

    public void NavigateToPage(Type pageType)
    {
        ViewModel.NavigateToPage(pageType);
    }

    private async void SettingsWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _isClosing = false;
        AttachViewModelEvents();
        CancellationToken token = RestartVisualWork();
        RootNavigation.IsPaneOpen = false;
        ViewModel.ActivateNavigation(ViewModel.CurrentPageType);

        // wrkaround for WPF-UI NavigationView theme change bug:
        // force pane initialization by toggling it once to prevent width corruption on theme changes
        // not sure why this has to be done
        try
        {
            await Task.Delay(100, token);
            RootNavigation.IsPaneOpen = true;
            await Task.Delay(10, token);
            RootNavigation.IsPaneOpen = false;
        }
        catch (OperationCanceledException)
        {
            // Closing or a newer visual refresh superseded this workaround.
        }
    }

    private void OnNavigationRequested(object? sender, Type pageType)
    {
        if (_isClosing)
        {
            return;
        }

        if (Dispatcher.CheckAccess())
        {
            RootNavigation.Navigate(pageType);
        }
        else
        {
            _ = Dispatcher.InvokeAsync(() => RootNavigation.Navigate(pageType));
        }
    }

    private void OnThemeRefreshRequested(object? sender, EventArgs e)
    {
        if (_isClosing)
        {
            return;
        }

        if (Dispatcher.CheckAccess())
        {
            _ = RefreshNavigationThemeAsync();
        }
        else
        {
            _ = Dispatcher.InvokeAsync(
                () => _ = RefreshNavigationThemeAsync());
        }
    }

    private async Task RefreshNavigationThemeAsync()
    {
        CancellationToken token = RestartVisualWork();
        bool wasPaneOpen = RootNavigation.IsPaneOpen;
        try
        {
            await Task.Delay(100, token);
            if (!IsLoaded || _isClosing)
            {
                return;
            }

            RootNavigation.IsPaneOpen = !wasPaneOpen;
            await Task.Delay(10, token);
            if (!IsLoaded || _isClosing)
            {
                return;
            }

            RootNavigation.IsPaneOpen = wasPaneOpen;
            await Task.Delay(300, token);
            if (IsLoaded &&
                !_isClosing &&
                ViewModel.CurrentPageType is { } pageType)
            {
                RootNavigation.Navigate(pageType);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer theme refresh or window closing owns the visual state.
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Error during NavigationView theme change workaround");
        }
    }

    private void SettingsWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _isClosing = true;
        CancelVisualWork();
        DetachViewModelEvents();
        ViewModel.DeactivateNavigation();
        PreviewMouseWheel -= SettingsWindow_PreviewMouseWheel;
        SizeChanged -= SettingsWindow_SizeChanged;
        ViewModel.SaveSettings();
    }

    private void AttachViewModelEvents()
    {
        if (_viewModelEventsAttached)
        {
            return;
        }

        ViewModel.NavigationRequested += OnNavigationRequested;
        ViewModel.ThemeRefreshRequested += OnThemeRefreshRequested;
        _viewModelEventsAttached = true;
    }

    private void DetachViewModelEvents()
    {
        if (!_viewModelEventsAttached)
        {
            return;
        }

        ViewModel.NavigationRequested -= OnNavigationRequested;
        ViewModel.ThemeRefreshRequested -= OnThemeRefreshRequested;
        _viewModelEventsAttached = false;
    }

    private CancellationToken RestartVisualWork()
    {
        CancelVisualWork();
        _visualWorkCts = new CancellationTokenSource();
        return _visualWorkCts.Token;
    }

    private void CancelVisualWork()
    {
        _visualWorkCts?.Cancel();
        _visualWorkCts?.Dispose();
        _visualWorkCts = null;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SaveSettings();
        Close();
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
            catch (Exception ex)
            {
                Logger.Error(ex, "Error resetting scroll position in SettingsWindow");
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

        double targetOffset = scrollViewer.VerticalOffset - e.Delta;
        targetOffset = Math.Max(0, Math.Min(scrollViewer.ScrollableHeight, targetOffset));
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

                double viewportHeight = Math.Max(120, frame.ActualHeight - 8);
                if (!double.IsNaN(viewportHeight) && viewportHeight > 0)
                {
                    scrollViewer.Height = viewportHeight;
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Error syncing settings page scroll viewport");
            }
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void RootNavigation_OnNavigated(object sender, NavigatedEventArgs e)
    {
        Type? pageType = e.Page?.GetType();
        if (pageType is not null)
        {
            ViewModel.AcceptNavigatedPage(pageType);
        }

        SyncCurrentPageScrollViewerViewport();
        ResetScrollPosition();
    }

}
