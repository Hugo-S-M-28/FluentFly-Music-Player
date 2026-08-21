using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.ViewModels;
using MicaWPF.Controls;
using MicaWPF.Core.Extensions;
using System.Windows;

namespace FluentFlyoutWPF;

#region Main Window View

public partial class MainWindow : MicaWindow
{
    #region View Model Accessor

    public MainWindowViewModel ViewModel { get; }

    #endregion

    #region Constructor & Window Initialization

    public MainWindow(
        MainWindowViewModel viewModel,
        IAudioSpectrumSource spectrumSource,
        IAlchemyFrameScheduler frameScheduler)
    {
        ViewModel = viewModel;
        DataContext = ViewModel;
        WindowHelper.SetNoActivate(this);
        InitializeComponent();
        MediaBackdropBehavior.SetSpectrumSource(BackgroundImageBackground, spectrumSource);
        MediaBackdropBehavior.SetFrameScheduler(BackgroundImageBackground, frameScheduler);
        MediaBackdropBehavior.SetSpectrumSource(this, spectrumSource);
        MediaBackdropBehavior.SetFrameScheduler(this, frameScheduler);
        WindowHelper.SetTopmost(this);

        WindowStartupLocation = WindowStartupLocation.Manual;
        CustomWindowChrome.CaptionHeight = 0;
        Loaded += (_, _) => this.EnableBackdrop();
    }

    #endregion

    #region Visual State & Sizing Events

    private void SongTitle_SizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        ViewModel.UpdateTitleActualHeight(e.NewSize.Height);
    }

    #endregion
}

#endregion
