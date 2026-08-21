using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using System;
using System.Windows;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.Views.Windows;

#region Log Viewer Window View

public partial class LogViewerWindow : FluentWindow
{
    #region View Model Accessor

    private readonly LogViewerWindowViewModel _viewModel;

    #endregion

    #region Constructor & Window Initialization

    public LogViewerWindow(
        LogViewerWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = _viewModel;

        _viewModel.RequestScrollToBottom += OnRequestScrollToBottom;
        _viewModel.CopyRequested += OnCopyRequested;
        Closed += OnClosed;
    }

    #endregion

    #region DataGrid Auto-Scroll & Clipboard Handlers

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

    #endregion

    #region Window Lifecycle

    private void OnClosed(
        object? sender,
        EventArgs e)
    {
        Closed -= OnClosed;
        _viewModel.RequestScrollToBottom -= OnRequestScrollToBottom;
        _viewModel.CopyRequested -= OnCopyRequested;
    }

    #endregion
}

#endregion
