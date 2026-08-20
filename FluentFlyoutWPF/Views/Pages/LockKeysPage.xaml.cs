using System.Windows.Controls;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;

namespace FluentFlyoutWPF.Views.Pages;

public partial class LockKeysPage : Page
{
    public LockKeysPage(LockKeysPageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
