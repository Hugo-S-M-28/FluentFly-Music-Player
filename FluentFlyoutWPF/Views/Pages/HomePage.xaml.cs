using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

#region Home Page View

public partial class HomePage : Page
{
    #region View Model Accessor

    public HomePageViewModel ViewModel { get; }

    #endregion

    #region Constructor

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

    #endregion

    #region Page Lifecycle & Layout Updates

    private void Page_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        ViewModel.Activate();
        ViewModel.UpdateLayout(ActualWidth);
    }

    private void Page_Unloaded(
        object sender,
        RoutedEventArgs e) =>
        ViewModel.Deactivate();

    private void Page_SizeChanged(
        object sender,
        SizeChangedEventArgs e) =>
        ViewModel.UpdateLayout(e.NewSize.Width);

    #endregion
}

#endregion
