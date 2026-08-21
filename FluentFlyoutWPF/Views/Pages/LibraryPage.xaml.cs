using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

#region Library Page View

public partial class LibraryPage : Page
{
    #region View Model Accessor

    public LibraryPageViewModel ViewModel { get; }

    #endregion

    #region Constructor

    public LibraryPage(
        LibraryPageViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = ViewModel;
    }

    #endregion
}

#endregion
