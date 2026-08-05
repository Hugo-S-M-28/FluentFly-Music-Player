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

namespace FluentFlyoutWPF.Classes.Behaviors;

public static class PlaylistInteractionBehavior
{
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

    private sealed class PlaylistInteractionHandler : IDisposable
    {
        private const double DragThreshold = 6;
        private readonly ListView _listView;
        private readonly Border _dropIndicator;
        private readonly PlaylistControlViewModel _viewModel;
        private readonly ObservableCollection<TrackModel> _playlistItems;
        private readonly IPlaybackService _playbackService;
        private Point _dragStartPoint;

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

            _playbackService.QueueChanged += PlaybackServiceOnQueueChanged;
            _playbackService.TrackChanged += PlaybackServiceOnTrackChanged;
            _playbackService.PropertyChanged += PlaybackServiceOnPropertyChanged;
        }

        public void Dispose()
        {
            _playbackService.QueueChanged -= PlaybackServiceOnQueueChanged;
            _playbackService.TrackChanged -= PlaybackServiceOnTrackChanged;
            _playbackService.PropertyChanged -= PlaybackServiceOnPropertyChanged;
        }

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
            DragDrop.DoDragDrop(_listView, data, DragDropEffects.Move);
            HideDropIndicator();
        }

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
            ShowDropIndicator(GetDropTargetIndex(e));
        }

        public void OnDragLeave(object sender, DragEventArgs e)
        {
            HideDropIndicator();
        }

        public void OnDrop(object sender, DragEventArgs e)
        {
            HideDropIndicator();

            var payload = new DropPayload { TargetIndex = GetDropTargetIndex(e) };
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

                e.Handled = true;
                return;
            }

            if (e.Data.GetDataPresent("PlaylistTrackIndex"))
            {
                payload.MovedIndices = new List<int> { (int)e.Data.GetData("PlaylistTrackIndex") };
                payload.Operation = DropOperation.Reorder;
                _viewModel.ProcessDropCommand.Execute(payload);
                e.Handled = true;
            }
        }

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
            }

            Canvas.SetTop(_dropIndicator, yPosition);
            _dropIndicator.Width = Math.Max(0, _listView.ActualWidth - 24);
            _dropIndicator.Visibility = Visibility.Visible;
        }

        private void HideDropIndicator()
        {
            _dropIndicator.Visibility = Visibility.Collapsed;
        }

        private int GetDropTargetIndex(DragEventArgs e)
        {
            var targetItem = FindAncestor<ListViewItem>((DependencyObject)e.OriginalSource);
            if (targetItem != null)
            {
                int targetIndex = _listView.ItemContainerGenerator.IndexFromContainer(targetItem);
                var posInItem = e.GetPosition(targetItem);
                if (posInItem.Y > targetItem.ActualHeight / 2)
                {
                    targetIndex++;
                }

                return targetIndex;
            }

            return _listView.Items.Count;
        }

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
    }
}
