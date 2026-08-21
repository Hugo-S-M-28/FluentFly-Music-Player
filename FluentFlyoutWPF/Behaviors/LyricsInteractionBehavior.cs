using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;

namespace FluentFlyoutWPF.Behaviors;

public static class LyricsInteractionBehavior
{
    #region Attached Dependency Properties & Accessors

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(LyricsInteractionBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty ActiveIndexProperty =
        DependencyProperty.RegisterAttached(
            "ActiveIndex",
            typeof(int),
            typeof(LyricsInteractionBehavior),
            new PropertyMetadata(-1, OnActiveIndexChanged));

    public static readonly DependencyProperty ScrollOffsetProperty =
        DependencyProperty.RegisterAttached(
            "ScrollOffset",
            typeof(double),
            typeof(LyricsInteractionBehavior),
            new PropertyMetadata(0.0, OnScrollOffsetChanged));

    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached(
            "State",
            typeof(LyricsState),
            typeof(LyricsInteractionBehavior),
            new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    public static int GetActiveIndex(DependencyObject obj) => (int)obj.GetValue(ActiveIndexProperty);
    public static void SetActiveIndex(DependencyObject obj, int value) => obj.SetValue(ActiveIndexProperty, value);

    public static double GetScrollOffset(DependencyObject obj) => (double)obj.GetValue(ScrollOffsetProperty);
    public static void SetScrollOffset(DependencyObject obj, double value) => obj.SetValue(ScrollOffsetProperty, value);

    #endregion

    #region Behavior Attachment & Event Routing

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox listBox) return;

        listBox.PreviewMouseLeftButtonDown -= ListBox_PreviewMouseLeftButtonDown;
        listBox.PreviewMouseLeftButtonUp -= ListBox_PreviewMouseLeftButtonUp;
        listBox.PreviewMouseWheel -= ListBox_PreviewMouseWheel;
        listBox.PreviewTouchDown -= ListBox_PreviewTouchDown;
        listBox.DataContextChanged -= ListBox_DataContextChanged;
        listBox.Loaded -= ListBox_Loaded;

        if (listBox.GetValue(StateProperty) is LyricsState oldState)
        {
            oldState.Dispose();
            listBox.ClearValue(StateProperty);
        }

        if ((bool)e.NewValue)
        {
            var state = new LyricsState(listBox);
            listBox.SetValue(StateProperty, state);

            listBox.PreviewMouseLeftButtonDown += ListBox_PreviewMouseLeftButtonDown;
            listBox.PreviewMouseLeftButtonUp += ListBox_PreviewMouseLeftButtonUp;
            listBox.PreviewMouseWheel += ListBox_PreviewMouseWheel;
            listBox.PreviewTouchDown += ListBox_PreviewTouchDown;
            listBox.DataContextChanged += ListBox_DataContextChanged;
            listBox.Loaded += ListBox_Loaded;
        }
    }

    private static void OnActiveIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ListBox listBox && listBox.GetValue(StateProperty) is LyricsState state)
        {
            state.OnActiveIndexChanged((int)e.NewValue);
        }
    }

    private static void OnScrollOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ListBox listBox && listBox.GetValue(StateProperty) is LyricsState state)
        {
            state.ScrollViewer?.ScrollToVerticalOffset((double)e.NewValue);
        }
    }

    private static void ListBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is ListBox listBox && listBox.GetValue(StateProperty) is LyricsState state)
        {
            state.EnsureScrollViewer();
        }
    }

    private static void ListBox_DataContextChanged(object? sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is ListBox listBox && listBox.GetValue(StateProperty) is LyricsState state)
        {
            state.UpdateViewModel(e.NewValue as NowPlayingViewModel);
        }
    }

    private static void ListBox_PreviewMouseLeftButtonDown(object? sender, MouseButtonEventArgs e)
    {
        if (sender is ListBox listBox && listBox.GetValue(StateProperty) is LyricsState state)
        {
            state.MouseDownPos = e.GetPosition(listBox);
        }
    }

    private static void ListBox_PreviewMouseLeftButtonUp(object? sender, MouseButtonEventArgs e)
    {
        if (sender is ListBox listBox && listBox.GetValue(StateProperty) is LyricsState state)
        {
            if (state.ViewModel == null || state.ViewModel.IsUserSeeking) return;

            var currentPos = e.GetPosition(listBox);
            if (Math.Abs(currentPos.X - state.MouseDownPos.X) > 10 || Math.Abs(currentPos.Y - state.MouseDownPos.Y) > 10)
            {
                return;
            }

            var element = e.OriginalSource as FrameworkElement;
            if (element?.DataContext is LyricLine or LyricWord)
            {
                state.ViewModel.SeekFromLyricsTarget(element.DataContext);
                state.ResumeAutoScroll();
                if (element.DataContext is LyricLine clickedLine)
                {
                    int index = listBox.Items.IndexOf(clickedLine);
                    if (index >= 0)
                    {
                        state.OnActiveIndexChanged(index);
                    }
                }
            }
        }
    }

    private static void ListBox_PreviewMouseWheel(object? sender, MouseWheelEventArgs e)
    {
        if (sender is ListBox listBox && listBox.GetValue(StateProperty) is LyricsState state)
        {
            state.PauseAutoScroll();
        }
    }

    private static void ListBox_PreviewTouchDown(object? sender, TouchEventArgs e)
    {
        if (sender is ListBox listBox && listBox.GetValue(StateProperty) is LyricsState state)
        {
            state.PauseAutoScroll();
        }
    }

    #endregion

    #region Nested LyricsState Class

    private sealed class LyricsState : IDisposable
    {
        #region State Fields & Constructor

        private readonly ListBox _listBox;
        private readonly DispatcherTimer _resumeTimer;
        private NowPlayingViewModel? _viewModel;
        private bool _isAutoScrollPaused;
        private bool _isScrollQueued;

        public ScrollViewer? ScrollViewer { get; private set; }
        public Point MouseDownPos { get; set; }
        public NowPlayingViewModel? ViewModel => _viewModel;

        public LyricsState(ListBox listBox)
        {
            _listBox = listBox;
            _resumeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _resumeTimer.Tick += (s, e) => ResumeAutoScroll();

            EnsureScrollViewer();
            UpdateViewModel(listBox.DataContext as NowPlayingViewModel);
        }

        #endregion

        #region Auto-Scroll Control (Pause / Resume / Reset)

        public void EnsureScrollViewer()
        {
            if (ScrollViewer == null)
            {
                ScrollViewer = FindVisualChild<ScrollViewer>(_listBox);
            }
        }

        public void PauseAutoScroll()
        {
            _isAutoScrollPaused = true;
            _listBox.BeginAnimation(ScrollOffsetProperty, null);
            _resumeTimer.Stop();
            _resumeTimer.Start();
            if (_viewModel != null)
            {
                _viewModel.CanResumeLyricsSync = true;
            }
        }

        public void ResumeAutoScroll()
        {
            _isAutoScrollPaused = false;
            _resumeTimer.Stop();
            if (_viewModel != null)
            {
                _viewModel.CanResumeLyricsSync = false;
                if (_viewModel.ActiveLyricIndex >= 0)
                {
                    OnActiveIndexChanged(_viewModel.ActiveLyricIndex);
                }
            }
        }

        public void ResetToTop()
        {
            _listBox.BeginAnimation(ScrollOffsetProperty, null);
            _isAutoScrollPaused = false;
            _resumeTimer.Stop();
            if (_viewModel != null) _viewModel.CanResumeLyricsSync = false;
            ScrollViewer?.ScrollToTop();
        }

        #endregion

        #region Smooth Scrolling Animation Engine

        public void OnActiveIndexChanged(int newIndex)
        {
            if (_isAutoScrollPaused || newIndex < 0 || newIndex >= _listBox.Items.Count)
                return;

            if (_isScrollQueued) return;
            _isScrollQueued = true;

            _ = _listBox.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                _isScrollQueued = false;
                PerformLyricsScroll(newIndex);
            });
        }

        private void PerformLyricsScroll(int targetIndex)
        {
            EnsureScrollViewer();
            if (ScrollViewer == null || _isAutoScrollPaused || targetIndex < 0 || targetIndex >= _listBox.Items.Count)
                return;

            var container = _listBox.ItemContainerGenerator.ContainerFromIndex(targetIndex) as FrameworkElement;
            if (container == null)
            {
                // If container is not materialized due to virtualization, perform an instant non-animated estimate jump
                double totalItems = Math.Max(1, _listBox.Items.Count);
                double estimatedOffset = (targetIndex / totalItems) * ScrollViewer.ScrollableHeight;
                estimatedOffset = Math.Clamp(estimatedOffset, 0, ScrollViewer.ScrollableHeight);

                ScrollViewer.ScrollToVerticalOffset(estimatedOffset);
                ScrollViewer.UpdateLayout();
                container = _listBox.ItemContainerGenerator.ContainerFromIndex(targetIndex) as FrameworkElement;
            }

            if (container == null)
                return;

            try
            {
                var transform = container.TransformToAncestor(ScrollViewer);
                var positionInScrollViewer = transform.Transform(new Point(0, 0));

                double targetOffset = ScrollViewer.VerticalOffset
                                      + positionInScrollViewer.Y
                                      - (ScrollViewer.ViewportHeight / 2.0)
                                      + (container.ActualHeight / 2.0);

                if (double.IsNaN(targetOffset) || double.IsInfinity(targetOffset))
                    return;

                targetOffset = Math.Clamp(targetOffset, 0.0, ScrollViewer.ScrollableHeight);

                if (Math.Abs(ScrollViewer.VerticalOffset - targetOffset) > 1.0)
                {
                    // Cancel any previous animation and set base value
                    _listBox.BeginAnimation(ScrollOffsetProperty, null);
                    SetScrollOffset(_listBox, ScrollViewer.VerticalOffset);

                    var anim = new DoubleAnimation
                    {
                        From = ScrollViewer.VerticalOffset,
                        To = targetOffset,
                        Duration = TimeSpan.FromMilliseconds(380),
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    };
                    AnimationHelper.ApplyDesiredFrameRate(anim);
                    _listBox.BeginAnimation(ScrollOffsetProperty, anim, HandoffBehavior.SnapshotAndReplace);
                }
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Error(ex, "Error during lyrics scroll animation");
            }
        }

        #endregion

        #region ViewModel Synchronization & Property Events

        public void UpdateViewModel(NowPlayingViewModel? newViewModel)
        {
            if (_viewModel != null)
            {
                _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
            }

            _viewModel = newViewModel;

            if (_viewModel != null)
            {
                _viewModel.PropertyChanged += ViewModel_PropertyChanged;
            }
        }

        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(NowPlayingViewModel.CanResumeLyricsSync))
            {
                if (_viewModel != null && !_viewModel.CanResumeLyricsSync)
                {
                    _listBox.Dispatcher.Invoke(ResumeAutoScroll);
                }
            }
            else if (e.PropertyName is nameof(NowPlayingViewModel.CurrentTrack)
                     or nameof(NowPlayingViewModel.HasLyrics))
            {
                _listBox.Dispatcher.Invoke(() =>
                {
                    ResetToTop();
                    if (_viewModel != null && _viewModel.ActiveLyricIndex >= 0)
                    {
                        OnActiveIndexChanged(_viewModel.ActiveLyricIndex);
                    }
                });
            }
        }

        #endregion

        #region Visual Tree Helpers & Disposal

        private static T? FindVisualChild<T>(DependencyObject obj) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(obj, i);
                if (child is T t) return t;
                T? childOfChild = FindVisualChild<T>(child);
                if (childOfChild != null) return childOfChild;
            }
            return null;
        }

        public void Dispose()
        {
            _resumeTimer.Stop();
            _listBox.BeginAnimation(ScrollOffsetProperty, null);
            if (_viewModel != null)
            {
                _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
                _viewModel = null;
            }
        }

        #endregion
    }

    #endregion
}
