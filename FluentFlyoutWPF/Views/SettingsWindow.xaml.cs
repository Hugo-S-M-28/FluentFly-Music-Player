// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.Views.Pages;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF;

#region Settings Window View

public partial class SettingsWindow : FluentWindow
{
    #region View Model Accessor & Visual Lifetime

    private readonly CancellationTokenSource _visualLifetime = new();
    private bool _isSyncingPane;

    public SettingsWindowViewModel ViewModel { get; }

    #endregion

    #region Constructor & Window Initialization

    public SettingsWindow(
        SettingsWindowViewModel viewModel)
    {
        InitializeComponent();

        ViewModel = viewModel;
        DataContext = ViewModel;

        SettingsWindowBounds fittedSize =
            ViewModel.WindowModel.CalculateInitialBounds(
                Width,
                Height,
                SystemParameters.WorkArea.Width,
                SystemParameters.WorkArea.Height);

        MinWidth = fittedSize.MinimumWidth;
        MinHeight = fittedSize.MinimumHeight;
        Width = fittedSize.Width;
        Height = fittedSize.Height;

        _isSyncingPane = true;
        RootNavigation.SetCurrentValue(
            NavigationView.IsPaneOpenProperty,
            ViewModel.Settings.SettingsPaneOpen);
        _isSyncingPane = false;

        ViewModel.NavigationRequested += OnNavigationRequested;
        ViewModel.ThemeRefreshRequested += OnThemeRefreshRequested;

        PreviewMouseWheel += SettingsWindow_PreviewMouseWheel;
        SizeChanged += SettingsWindow_SizeChanged;
    }

    #endregion

    #region Window Lifecycle & Cleanup

    private async void SettingsWindow_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        CancellationToken visualToken = _visualLifetime.Token;
        bool targetPaneOpen = ViewModel.Settings.SettingsPaneOpen;

        _isSyncingPane = true;
        RootNavigation.IsPaneOpen = targetPaneOpen;

        // Workaround for the WPF-UI NavigationView theme-change bug.
        // Force pane initialization by toggling it once if needed, then
        // restore the user's saved compact/expanded preference.
        try
        {
            await Task.Delay(100, visualToken);

            RootNavigation.IsPaneOpen = !targetPaneOpen;

            await Task.Delay(10, visualToken);

            RootNavigation.IsPaneOpen = targetPaneOpen;
        }
        catch (OperationCanceledException)
        {
            // Closing the window cancels the pending visual workaround.
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Settings visual initialization failed: {ex}");
        }
        finally
        {
            RootNavigation.IsPaneOpen = targetPaneOpen;
            _isSyncingPane = false;
        }
    }

    private void SettingsWindow_Closing(
        object sender,
        CancelEventArgs e)
    {
        _visualLifetime.Cancel();

        ViewModel.Settings.SettingsPaneOpen = RootNavigation.IsPaneOpen;

        ViewModel.NavigationRequested -= OnNavigationRequested;
        ViewModel.ThemeRefreshRequested -= OnThemeRefreshRequested;

        PreviewMouseWheel -= SettingsWindow_PreviewMouseWheel;
        SizeChanged -= SettingsWindow_SizeChanged;

        _visualLifetime.Dispose();
    }

    #endregion

    #region Navigation Routing & Host Integration

    public void NavigateToSection(
        SettingsSection section)
    {
        ViewModel.NavigateToSection(section);
    }

    private void OnNavigationRequested(
        object? sender,
        SettingsNavigationRequest request)
    {
        RootNavigation.Navigate(
            SettingsHomePageResolver.ResolvePage(
                request.Section,
                request.PlaybackMode));
    }

    private void RootNavigation_OnNavigated(
        object sender,
        NavigatedEventArgs e)
    {
        Type? pageType = e.Page?.GetType();

        if (pageType is not null)
        {
            ViewModel.AcceptNavigatedSection(
                SettingsHomePageResolver.ResolveSection(pageType));
        }

        SyncCurrentPageScrollViewerViewport();
        ResetScrollPosition();
    }

    #endregion

    #region Navigation Pane State Synchronization

    private void RootNavigation_PaneOpened(
        NavigationView sender,
        RoutedEventArgs args)
    {
        if (!_isSyncingPane && ViewModel.Settings is not null)
        {
            ViewModel.Settings.SettingsPaneOpen = true;
        }
    }

    private void RootNavigation_PaneClosed(
        NavigationView sender,
        RoutedEventArgs args)
    {
        if (!_isSyncingPane && ViewModel.Settings is not null)
        {
            ViewModel.Settings.SettingsPaneOpen = false;
        }
    }

    #endregion

    #region Theme Refresh Animation

    private async void OnThemeRefreshRequested(
        object? sender,
        EventArgs e)
    {
        CancellationToken visualToken = _visualLifetime.Token;

        try
        {
            await Dispatcher.InvokeAsync(
                async () =>
                {
                    bool wasPaneOpen = ViewModel.Settings.SettingsPaneOpen;
                    _isSyncingPane = true;

                    await Task.Delay(100, visualToken);

                    if (!IsLoaded)
                    {
                        _isSyncingPane = false;
                        return;
                    }

                    RootNavigation.IsPaneOpen = !wasPaneOpen;

                    await Task.Delay(10, visualToken);

                    if (!IsLoaded)
                    {
                        _isSyncingPane = false;
                        return;
                    }

                    RootNavigation.IsPaneOpen = wasPaneOpen;
                    _isSyncingPane = false;

                    await Task.Delay(300, visualToken);

                    if (!IsLoaded)
                    {
                        return;
                    }

                    SettingsNavigationRequest request =
                        ViewModel.CurrentNavigationRequest;

                    RootNavigation.Navigate(
                        SettingsHomePageResolver.ResolvePage(
                            request.Section,
                            request.PlaybackMode));
                },
                DispatcherPriority.Loaded
            ).Task.Unwrap();
        }
        catch (OperationCanceledException)
        {
            // The visual-only refresh is canceled when the window closes.
        }
        catch
        {
            // The visual tree may disappear while the theme transition is pending.
        }
        finally
        {
            _isSyncingPane = false;
        }
    }

    #endregion

    #region Scroll & Viewport Synchronization

    private void SettingsWindow_SizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        SyncCurrentPageScrollViewerViewport();
    }

    private void SettingsWindow_PreviewMouseWheel(
        object sender,
        MouseWheelEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject source &&
            (VisualTreeHelperEx.FindAncestor<Slider>(source) != null ||
             VisualTreeHelperEx.FindAncestor<ComboBox>(source) != null ||
             VisualTreeHelperEx.FindAncestor<ScrollBar>(source) != null ||
             VisualTreeHelperEx.FindAncestor<ListBox>(source) != null))
        {
            return;
        }

        ScrollViewer? scrollViewer =
            FindCurrentPageScrollViewer();

        if (scrollViewer == null)
        {
            return;
        }

        if (scrollViewer.ScrollableHeight <= 0 &&
            scrollViewer.ComputedVerticalScrollBarVisibility != Visibility.Visible)
        {
            return;
        }

        double targetOffset =
            SettingsWindowModel.CalculateScrollOffset(
                scrollViewer.VerticalOffset,
                e.Delta,
                scrollViewer.ScrollableHeight);

        scrollViewer.ScrollToVerticalOffset(targetOffset);

        e.Handled = true;
    }

    private void ResetScrollPosition()
    {
        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                try
                {
                    RootNavigation.UpdateLayout();

                    SyncCurrentPageScrollViewerViewport();

                    ScrollViewer? contentScrollViewer =
                        FindCurrentPageScrollViewer();

                    contentScrollViewer?.ScrollToVerticalOffset(0);
                }
                catch
                {
                    // Ignore a visual-tree race while navigation is replacing the page.
                }
            }),
            DispatcherPriority.Loaded);
    }

    private void SyncCurrentPageScrollViewerViewport()
    {
        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                try
                {
                    RootNavigation.UpdateLayout();

                    Frame? frame =
                        FindVisualChild<Frame>(RootNavigation);

                    ScrollViewer? scrollViewer =
                        FindCurrentPageScrollViewer();

                    if (frame == null || scrollViewer == null)
                    {
                        return;
                    }

                    double viewportHeight =
                        SettingsWindowModel.CalculateViewportHeight(
                            frame.ActualHeight);

                    if (!double.IsNaN(viewportHeight) &&
                        viewportHeight > 0)
                    {
                        scrollViewer.Height = viewportHeight;
                    }
                }
                catch
                {
                    // Ignore a visual-tree race while the window is closing or navigating.
                }
            }),
            DispatcherPriority.Loaded);
    }

    #endregion

    #region Visual Tree Traversal

    private ScrollViewer? FindCurrentPageScrollViewer()
    {
        Frame? frame =
            FindVisualChild<Frame>(RootNavigation);

        if (frame?.Content is DependencyObject page)
        {
            return FindNamedPageScrollViewer(page);
        }

        return FindNamedPageScrollViewer(RootNavigation);
    }

    private static ScrollViewer? FindNamedPageScrollViewer(
        DependencyObject parent)
    {
        if (parent is FrameworkElement namedElement &&
            namedElement.Name == "PageScrollViewer" &&
            namedElement is ScrollViewer namedScrollViewer)
        {
            return namedScrollViewer;
        }

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child =
                VisualTreeHelper.GetChild(parent, i);

            ScrollViewer? result =
                FindNamedPageScrollViewer(child);

            if (result != null)
            {
                return result;
            }
        }

        return null;
    }

    private static T? FindVisualChild<T>(
        DependencyObject parent)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child =
                VisualTreeHelper.GetChild(parent, i);

            if (child is T typedChild)
            {
                return typedChild;
            }

            T? result = FindVisualChild<T>(child);

            if (result != null)
            {
                return result;
            }
        }

        return null;
    }

    #endregion
}

#endregion
