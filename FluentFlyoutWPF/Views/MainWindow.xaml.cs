using FluentFlyout.Classes;
using FluentFlyout.Classes.Utils;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.ViewModels;
using MicaWPF.Controls;
using MicaWPF.Core.Extensions;
using System.Windows;


namespace FluentFlyoutWPF;

public partial class MainWindow : MicaWindow
{
    public MainWindowViewModel ViewModel { get; }

    public MainWindow(MainWindowViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = ViewModel;
        WindowHelper.SetNoActivate(this);
        InitializeComponent();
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

