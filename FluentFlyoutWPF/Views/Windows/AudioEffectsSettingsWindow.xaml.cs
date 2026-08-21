using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using System;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.Views.Windows;

#region Audio Effects Settings Window View

public partial class AudioEffectsSettingsWindow : FluentWindow
{
    #region View Model Accessor

    private readonly AudioEffectsSettingsWindowViewModel _viewModel;

    #endregion

    #region Constructor & Window Initialization

    public AudioEffectsSettingsWindow(
        AudioEffectsSettingsWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = _viewModel;
    }

    #endregion

    #region Window Lifecycle

    protected override void OnClosed(
        EventArgs e)
    {
        _viewModel.Dispose();
        base.OnClosed(e);
    }

    #endregion
}

#endregion
