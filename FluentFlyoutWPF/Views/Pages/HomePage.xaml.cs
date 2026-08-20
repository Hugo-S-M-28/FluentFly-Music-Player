using System.Windows;
using System.Windows.Controls;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;

namespace FluentFlyoutWPF.Views.Pages;

public partial class HomePage : Page
{
    public HomePageViewModel ViewModel { get; }

    public HomePage(
        HomePageViewModel viewModel,
        IAudioSpectrumSource spectrumSource,
        IAlchemyFrameScheduler frameScheduler)
    {
        ViewModel = viewModel;
        InitializeComponent();
        MediaBackdropBehavior.SetSpectrumSource(BackgroundBlurImage, spectrumSource);
        MediaBackdropBehavior.SetFrameScheduler(BackgroundBlurImage, frameScheduler);
        DataContext = ViewModel;
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Activate();
        ViewModel.UpdateLayout(ActualWidth);
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e) =>
        ViewModel.Deactivate();

    private void Page_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ViewModel.UpdateLayout(e.NewSize.Width);
}
