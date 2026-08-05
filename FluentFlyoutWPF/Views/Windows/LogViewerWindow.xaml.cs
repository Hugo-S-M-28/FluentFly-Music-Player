using System.Windows;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.Views.Windows;

public partial class LogViewerWindow : FluentWindow
{
    private readonly LogViewerWindowViewModel _viewModel;

    public LogViewerWindow(LogViewerWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = _viewModel;

        _viewModel.RequestScrollToBottom += OnRequestScrollToBottom;
        _viewModel.CopyRequested += OnCopyRequested;
        Closed += OnClosed;
    }

    private void OnRequestScrollToBottom()
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (LogsDataGrid.Items.Count > 0)
            {
                var lastItem = LogsDataGrid.Items[^1];
                LogsDataGrid.ScrollIntoView(lastItem);
            }
        });
    }

    private void OnCopyRequested(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch
        {
            if (_viewModel.ClipboardFailureCommand.CanExecute(null))
            {
                _viewModel.ClipboardFailureCommand.Execute(null);
            }
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        Closed -= OnClosed;
        _viewModel.RequestScrollToBottom -= OnRequestScrollToBottom;
        _viewModel.CopyRequested -= OnCopyRequested;
    }
}
