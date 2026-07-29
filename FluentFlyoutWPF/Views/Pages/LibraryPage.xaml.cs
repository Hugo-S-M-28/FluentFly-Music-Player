using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Pages;

public partial class LibraryPage : Page
{
    public LibraryPageViewModel ViewModel { get; }

    public LibraryPage(LibraryPageViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = ViewModel;
    }

    private async void LibraryPage_Loaded(object sender, RoutedEventArgs e)
    {
        ViewModel.UpdateLayout(ActualWidth);
        await ViewModel.InitializeAsync();
    }

    private void LibraryPage_Unloaded(object sender, RoutedEventArgs e)
    {
        // View lifecycle cleanup
    }

    private void LibraryPage_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ViewModel.UpdateLayout(e.NewSize.Width);
}
