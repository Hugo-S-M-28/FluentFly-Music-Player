using System.Windows;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.ViewModels;
using MicaWPF.Controls;
using MicaWPF.Core.Extensions;

namespace FluentFlyoutWPF;

public partial class MainWindow : MicaWindow
{
    public MainWindowViewModel ViewModel { get; }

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

    private void SongTitle_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ViewModel.UpdateTitleActualHeight(e.NewSize.Height);
    }
}
