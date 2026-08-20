using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

public partial class LibraryPage : Page
{
    public LibraryPageViewModel ViewModel { get; }

    public LibraryPage(LibraryPageViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = ViewModel;
    }
}
