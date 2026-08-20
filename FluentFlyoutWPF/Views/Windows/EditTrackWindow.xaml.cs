using System;
using System.Windows;
using System.Windows.Input;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.Views.Windows;

public partial class EditTrackWindow : FluentWindow
{
    public EditTrackWindowViewModel ViewModel { get; }

    public EditTrackWindow(EditTrackWindowViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = ViewModel;

        // Hover effect for album art overlay (purely visual state management)
        AlbumArtBorder.MouseEnter += (_, _) => ArtOverlay.Opacity = 1;
        AlbumArtBorder.MouseLeave += (_, _) => ArtOverlay.Opacity = 0;
        ViewModel.VisualRefreshRequested += ViewModelOnVisualRefreshRequested;
        ViewModel.CloseRequested += ViewModelOnCloseRequested;
    }

    public void SelectLyricsTab()
    {
        if (FindName("LyricsTab") is System.Windows.Controls.TabItem tab)
        {
            tab.IsSelected = true;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        ViewModel.VisualRefreshRequested -= ViewModelOnVisualRefreshRequested;
        ViewModel.CloseRequested -= ViewModelOnCloseRequested;
        ViewModel.Cleanup();
        base.OnClosed(e);
    }

    private void ViewModelOnVisualRefreshRequested(object? sender, EventArgs e) =>
        UpdateLayout();

    private void ViewModelOnCloseRequested(object? sender, EventArgs e) => Close();

    private void InsertTimestampButton_Click(object sender, RoutedEventArgs e) =>
        InsertTimestampAtSelection();

    private void LyricsBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F5 &&
            !(e.Key == Key.S && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)))
        {
            return;
        }

        InsertTimestampAtSelection();
        e.Handled = true;
    }

    private void InsertTimestampAtSelection()
    {
        LyricsBox.CaretIndex = ViewModel.InsertTimestamp(
            LyricsBox.SelectionStart,
            LyricsBox.SelectionLength);
        LyricsBox.Focus();
    }
}
