using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;

namespace FluentFlyoutWPF.Behaviors;

public static class PlaylistInteractionBehavior
{
    #region Attached Dependency Properties & Accessors

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(PlaylistInteractionBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.RegisterAttached(
            "ViewModel",
            typeof(PlaylistControlViewModel),
            typeof(PlaylistInteractionBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty DropIndicatorProperty =
        DependencyProperty.RegisterAttached(
            "DropIndicator",
            typeof(Border),
            typeof(PlaylistInteractionBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty HandlerProperty =
        DependencyProperty.RegisterAttached(
            "Handler",
            typeof(PlaylistInteractionHandler),
            typeof(PlaylistInteractionBehavior));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);
    public static PlaylistControlViewModel? GetViewModel(DependencyObject obj) => (PlaylistControlViewModel?)obj.GetValue(ViewModelProperty);
    public static void SetViewModel(DependencyObject obj, PlaylistControlViewModel? value) => obj.SetValue(ViewModelProperty, value);
    public static Border? GetDropIndicator(DependencyObject obj) => (Border?)obj.GetValue(DropIndicatorProperty);
    public static void SetDropIndicator(DependencyObject obj, Border? value) => obj.SetValue(DropIndicatorProperty, value);

    #endregion

    #region Auto-Scroll Acceleration Math

    public static double CalculateAutoScrollDelta(double pointerY, double viewportHeight)
    {
        // Smooth acceleration: slow near the threshold boundary, fast at the very edge.
        // Max speed = 28px per 16ms tick (~1750px/s), comfortable for long playlists.
        const double threshold = 60.0;
        const double maxSpeed = 28.0;
        if (pointerY < threshold)
        {
            double factor = Math.Pow((threshold - Math.Max(0, pointerY)) / threshold, 1.6);
            return -maxSpeed * factor;
        }
        if (pointerY > viewportHeight - threshold)
        {
            double factor = Math.Pow((Math.Min(viewportHeight, pointerY) - (viewportHeight - threshold)) / threshold, 1.6);
            return maxSpeed * factor;
        }
        return 0.0;
    }

    public static double CalculateNextAutoScrollOffset(double currentOffset, double delta, double maxOffset)
    {
        return Math.Clamp(currentOffset + delta, 0.0, maxOffset);
    }

    #endregion

    #region Behavior Attachment & Event Hooking

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListView listView)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            listView.Loaded += ListViewOnLoaded;
            listView.Unloaded += ListViewOnUnloaded;
            if (listView.IsLoaded)
            {
                Attach(listView);
            }
        }
        else
        {
            listView.Loaded -= ListViewOnLoaded;
            listView.Unloaded -= ListViewOnUnloaded;
            Detach(listView);
        }
    }

    private static void ListViewOnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is ListView listView)
        {
            Attach(listView);
        }
    }

    private static void ListViewOnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is ListView listView)
        {
            Detach(listView);
        }
    }

    private static void Attach(ListView listView)
    {
        var viewModel = GetViewModel(listView);
        var dropIndicator = GetDropIndicator(listView);
        if (viewModel == null || dropIndicator == null || listView.GetValue(HandlerProperty) != null)
        {
            return;
        }

        var handler = new PlaylistInteractionHandler(listView, dropIndicator, viewModel);
        listView.SetValue(HandlerProperty, handler);

        listView.PreviewMouseLeftButtonDown += handler.OnPreviewMouseLeftButtonDown;
        listView.PreviewMouseMove += handler.OnPreviewMouseMove;
        listView.DragOver += handler.OnDragOver;
        listView.DragLeave += handler.OnDragLeave;
        listView.Drop += handler.OnDrop;
        listView.KeyDown += handler.OnKeyDown;

        var playbackService = viewModel.Playback;
        viewModel.SyncQueue(playbackService.CurrentQueue);
        viewModel.UpdateUndoState();
        handler.SelectTrack(playbackService.CurrentTrack);
    }

    private static void Detach(ListView listView)
    {
        if (listView.GetValue(HandlerProperty) is PlaylistInteractionHandler handler)
        {
            listView.PreviewMouseLeftButtonDown -= handler.OnPreviewMouseLeftButtonDown;
            listView.PreviewMouseMove -= handler.OnPreviewMouseMove;
            listView.DragOver -= handler.OnDragOver;
            listView.DragLeave -= handler.OnDragLeave;
            listView.Drop -= handler.OnDrop;
            listView.KeyDown -= handler.OnKeyDown;

            handler.Dispose();
            listView.ClearValue(HandlerProperty);
        }
    }

    #endregion

    #region Nested PlaylistInteractionHandler Class

    private sealed class PlaylistInteractionHandler : IDisposable
    {
        #region Handler Fields & Dispatcher Timer Initialization

        private const double DragThreshold = 6;
        private readonly ListView _listView;
        private readonly Border _dropIndicator;
        private readonly PlaylistControlViewModel _viewModel;
        private readonly ObservableCollection<TrackModel> _playlistItems;
        private readonly IPlaybackService _playbackService;
        private readonly System.Windows.Threading.DispatcherTimer _autoScrollTimer;
        private Point _dragStartPoint;
        private Point _lastDragPoint;
        private bool _isDragging;
        private ScrollViewer? _scrollViewer;

        public PlaylistInteractionHandler(
            ListView listView,
            Border dropIndicator,
            PlaylistControlViewModel viewModel)
        {
            _listView = listView;
            _dropIndicator = dropIndicator;
            _viewModel = viewModel;
            _playlistItems = viewModel.PlaylistItems;
            _playbackService = viewModel.Playback;

            _autoScrollTimer = new System.Windows.Threading.DispatcherTimer(
                System.Windows.Threading.DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(16)  // ~60 fps
            };
            _autoScrollTimer.Tick += AutoScrollTimerOnTick;

            _playbackService.QueueChanged += PlaybackServiceOnQueueChanged;
            _playbackService.TrackChanged += PlaybackServiceOnTrackChanged;
            _playbackService.PropertyChanged += PlaybackServiceOnPropertyChanged;
        }

        #endregion

        #region Auto-Scroll Tick Engine

        private void AutoScrollTimerOnTick(object? sender, EventArgs e)
        {
            if (!_isDragging)
            {
                _autoScrollTimer.Stop();
                return;
            }

            var scrollViewer = EnsureScrollViewer();
            if (scrollViewer == null || scrollViewer.ScrollableHeight <= 0)
            {
                return;
            }

            double delta = CalculateAutoScrollDelta(_lastDragPoint.Y, scrollViewer.ViewportHeight);
            if (Math.Abs(delta) > 0.01)
            {
                double nextOffset = CalculateNextAutoScrollOffset(
                    scrollViewer.VerticalOffset,
                    delta,
                    scrollViewer.ScrollableHeight);

                if (Math.Abs(nextOffset - scrollViewer.VerticalOffset) > 0.001)
                {
                    scrollViewer.ScrollToVerticalOffset(nextOffset);
                    // Refresh the drop indicator asynchronously at Background priority
                    // so we don't block the render thread with a full UpdateLayout() pass.
                    _listView.Dispatcher.InvokeAsync(() =>
                    {
                        int targetIndex = CalculateDropTargetIndexFromPoint(_lastDragPoint);
                        ShowDropIndicator(targetIndex);
                    }, System.Windows.Threading.DispatcherPriority.Background);
                }
            }
        }

        #endregion

        #region Mouse Drag-and-Drop Gesture Processing

        public void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStartPoint = e.GetPosition(_listView);

            if (e.ClickCount == 2)
            {
                var sourceItem = FindAncestor<ListViewItem>((DependencyObject)e.OriginalSource);
                if (sourceItem?.DataContext is TrackModel track)
                {
                    _viewModel.PlayTrackCommand.Execute(track);
                    e.Handled = true;
                }
            }
        }

        public void OnPreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var currentPosition = e.GetPosition(_listView);
            var diff = currentPosition - _dragStartPoint;
            if (Math.Abs(diff.X) < DragThreshold && Math.Abs(diff.Y) < DragThreshold)
            {
                return;
            }

            var sourceItem = FindAncestor<ListViewItem>((DependencyObject)e.OriginalSource);
            if (sourceItem == null)
            {
                return;
            }

            int index = _listView.ItemContainerGenerator.IndexFromContainer(sourceItem);
            if (index < 0)
            {
                return;
            }

            var selectedIndices = new List<int>();
            if (_listView.SelectedItems.Contains(_playlistItems[index]))
            {
                foreach (var item in _listView.SelectedItems.OfType<TrackModel>())
                {
                    int idx = _playlistItems.IndexOf(item);
                    if (idx >= 0)
                    {
                        selectedIndices.Add(idx);
                    }
                }
            }
            else
            {
                selectedIndices.Add(index);
            }

            var data = new DataObject("PlaylistTrackIndices", selectedIndices);
            data.SetData("PlaylistTrackIndex", index);

            _isDragging = true;
            _lastDragPoint = currentPosition;
            _autoScrollTimer.Start();
            try
            {
                DragDrop.DoDragDrop(_listView, data, DragDropEffects.Move);
            }
            finally
            {
                _isDragging = false;
                _autoScrollTimer.Stop();
                HideDropIndicator();
            }
        }

        #endregion

        #region Drag Over & Drop Indicator Rendering

        public void OnDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
                return;
            }

            if (!e.Data.GetDataPresent("PlaylistTrackIndices") && !e.Data.GetDataPresent("PlaylistTrackIndex"))
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            e.Effects = DragDropEffects.Move;
            e.Handled = true;

            _lastDragPoint = e.GetPosition(_listView);
            int targetIndex = CalculateDropTargetIndexFromPoint(_lastDragPoint);
            ShowDropIndicator(targetIndex);

            // Ensure timer is active during drag
            if (!_autoScrollTimer.IsEnabled)
            {
                _isDragging = true;
                _autoScrollTimer.Start();
            }
        }

        public void OnDragLeave(object sender, DragEventArgs e)
        {
            _autoScrollTimer.Stop();
            HideDropIndicator();
        }

        private void ShowDropIndicator(int targetIndex)
        {
            double yPosition = 0;
            if (targetIndex >= 0 && _listView.Items.Count > 0)
            {
                int clampedIndex = Math.Min(targetIndex, _listView.Items.Count - 1);
                if (_listView.ItemContainerGenerator.ContainerFromIndex(clampedIndex) is ListViewItem container)
                {
                    var transform = container.TransformToAncestor(_listView);
                    var position = transform.Transform(new Point(0, 0));
                    yPosition = targetIndex >= _listView.Items.Count
                        ? position.Y + container.ActualHeight
                        : position.Y;
                }
                else
                {
                    // If the item is currently virtualized out of view, place indicator at top or bottom
                    var scrollViewer = EnsureScrollViewer();
                    if (scrollViewer != null)
                    {
                        double currentOffset = scrollViewer.VerticalOffset;
                        yPosition = targetIndex <= currentOffset ? 0 : _listView.ActualHeight - 4;
                    }
                }
            }

            Canvas.SetTop(_dropIndicator, yPosition);
            _dropIndicator.Width = Math.Max(0, _listView.ActualWidth - 24);
            _dropIndicator.Visibility = Visibility.Visible;
        }

        private void HideDropIndicator()
        {
            _dropIndicator.Visibility = Visibility.Collapsed;
        }

        private int CalculateDropTargetIndexFromPoint(Point pointInListView)
        {
            if (_playlistItems.Count == 0)
            {
                return 0;
            }

            // Hit test visual tree to find the item under cursor
            HitTestResult result = VisualTreeHelper.HitTest(_listView, pointInListView);
            if (result?.VisualHit != null)
            {
                var targetItem = FindAncestor<ListViewItem>(result.VisualHit);
                if (targetItem != null)
                {
                    int targetIndex = _listView.ItemContainerGenerator.IndexFromContainer(targetItem);
                    if (targetIndex >= 0)
                    {
                        var posInItem = _listView.TranslatePoint(pointInListView, targetItem);
                        if (posInItem.Y > targetItem.ActualHeight / 2)
                        {
                            targetIndex++;
                        }

                        return Math.Clamp(targetIndex, 0, _playlistItems.Count);
                    }
                }
            }

            // Fallback: If cursor is above top visible area, target is the top item
            if (pointInListView.Y < 30)
            {
                var scrollViewer = EnsureScrollViewer();
                if (scrollViewer != null && scrollViewer.VerticalOffset <= 0.01)
                {
                    return 0;
                }
                
                // Find top-most visible item
                for (int i = 0; i < _playlistItems.Count; i++)
                {
                    if (_listView.ItemContainerGenerator.ContainerFromIndex(i) is ListViewItem container)
                    {
                        return i;
                    }
                }
                return 0;
            }

            // Fallback: If cursor is below bottom visible area, target is the bottom item
            if (pointInListView.Y >= _listView.ActualHeight - 30)
            {
                var scrollViewer = EnsureScrollViewer();
                if (scrollViewer != null && scrollViewer.VerticalOffset >= scrollViewer.ScrollableHeight - 0.01)
                {
                    return _playlistItems.Count;
                }

                // Find bottom-most visible item
                for (int i = _playlistItems.Count - 1; i >= 0; i--)
                {
                    if (_listView.ItemContainerGenerator.ContainerFromIndex(i) is ListViewItem container)
                    {
                        return i + 1;
                    }
                }
                return _playlistItems.Count;
            }

            return _playlistItems.Count;
        }

        #endregion

        #region Drop Execution (File Import & Track Reordering)

        public void OnDrop(object sender, DragEventArgs e)
        {
            _isDragging = false;
            _autoScrollTimer.Stop();
            HideDropIndicator();

            var payload = new DropPayload { TargetIndex = CalculateDropTargetIndexFromPoint(e.GetPosition(_listView)) };
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                payload.Files = (string[])e.Data.GetData(DataFormats.FileDrop);
                payload.Operation = DropOperation.FileImport;
                _viewModel.ProcessDropCommand.Execute(payload);
                return;
            }

            if (e.Data.GetDataPresent("PlaylistTrackIndices"))
            {
                var oldIndices = (List<int>)e.Data.GetData("PlaylistTrackIndices");
                var movedTracks = oldIndices.Select(idx => _playlistItems[idx]).ToList();
                payload.MovedIndices = oldIndices;
                payload.Operation = DropOperation.Reorder;
                _viewModel.ProcessDropCommand.Execute(payload);

                _listView.SelectedItems.Clear();
                foreach (var track in movedTracks)
                {
                    _listView.SelectedItems.Add(track);
                }

                if (movedTracks.Count > 0)
                {
                    _listView.ScrollIntoView(movedTracks[0]);
                }

                e.Handled = true;
                return;
            }

            if (e.Data.GetDataPresent("PlaylistTrackIndex"))
            {
                int singleIndex = (int)e.Data.GetData("PlaylistTrackIndex");
                payload.MovedIndices = new List<int> { singleIndex };
                payload.Operation = DropOperation.Reorder;
                _viewModel.ProcessDropCommand.Execute(payload);

                if (singleIndex >= 0 && singleIndex < _playlistItems.Count)
                {
                    _listView.SelectedItem = _playlistItems[singleIndex];
                    _listView.ScrollIntoView(_playlistItems[singleIndex]);
                }

                e.Handled = true;
            }
        }

        #endregion

        #region Keyboard Navigation & Shortcuts

        public void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.Enter or Key.Return)
            {
                if (_listView.SelectedItem is TrackModel track)
                {
                    _viewModel.PlayTrackCommand.Execute(track);
                    e.Handled = true;
                    return;
                }
            }

            if (e.Key == Key.Delete)
            {
                var selected = _listView.SelectedItems.OfType<TrackModel>().ToList();
                foreach (var item in selected)
                {
                    _viewModel.RemoveFromQueueCommand.Execute(item);
                }

                e.Handled = _listView.SelectedItems.Count > 0;
                return;
            }

            if (e.Key == Key.Z && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && _viewModel.UndoCommand.CanExecute(null))
            {
                _viewModel.UndoCommand.Execute(null);
                e.Handled = true;
            }
        }

        #endregion

        #region Visual Tree & ScrollViewer Resolution Helpers

        private ScrollViewer? EnsureScrollViewer()
        {
            if (_scrollViewer == null)
            {
                _scrollViewer = FindVisualChild<ScrollViewer>(_listView);
            }
            return _scrollViewer;
        }

        public void SelectTrack(TrackModel? track)
        {
            if (track == null)
            {
                return;
            }

            for (int i = 0; i < _playlistItems.Count; i++)
            {
                if (_playlistItems[i].FilePath == track.FilePath)
                {
                    _listView.SelectedIndex = i;
                    _listView.ScrollIntoView(_playlistItems[i]);
                    break;
                }
            }
        }

        private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T match)
                {
                    return match;
                }

                if (current is Visual || current is System.Windows.Media.Media3D.Visual3D)
                {
                    current = VisualTreeHelper.GetParent(current);
                }
                else
                {
                    current = LogicalTreeHelper.GetParent(current);
                }
            }

            return null;
        }

        private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                {
                    return typedChild;
                }
                var descendant = FindVisualChild<T>(child);
                if (descendant != null)
                {
                    return descendant;
                }
            }
            return null;
        }

        #endregion

        #region Playback Service Event Synchronization

        private void PlaybackServiceOnQueueChanged(object? sender, EventArgs e)
        {
            _listView.Dispatcher.InvokeAsync(() =>
            {
                _viewModel.SyncQueue(_playbackService.CurrentQueue);
                _viewModel.UpdateUndoState();
                SelectTrack(_playbackService.CurrentTrack);
            });
        }

        private void PlaybackServiceOnTrackChanged(object? sender, EventArgs e)
        {
            _listView.Dispatcher.InvokeAsync(() =>
            {
                SelectTrack(_playbackService.CurrentTrack);
            });
        }

        private void PlaybackServiceOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(IPlaybackService.CanUndo) or nameof(IPlaybackService.UndoActionKind))
            {
                _listView.Dispatcher.InvokeAsync(_viewModel.UpdateUndoState);
            }
        }

        #endregion

        #region Resource Cleanup & Disposal

        public void Dispose()
        {
            _autoScrollTimer.Stop();
            _autoScrollTimer.Tick -= AutoScrollTimerOnTick;
            _playbackService.QueueChanged -= PlaybackServiceOnQueueChanged;
            _playbackService.TrackChanged -= PlaybackServiceOnTrackChanged;
            _playbackService.PropertyChanged -= PlaybackServiceOnPropertyChanged;
        }

        #endregion
    }

    #endregion
}
