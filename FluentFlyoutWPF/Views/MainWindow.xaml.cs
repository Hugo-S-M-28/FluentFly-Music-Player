using FluentFlyout.Classes;
using FluentFlyout.Classes.Utils;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.ViewModels;
using MicaWPF.Controls;
using MicaWPF.Core.Extensions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using FluentFlyoutWPF.Models;


namespace FluentFlyoutWPF;

public partial class MainWindow : MicaWindow
{
    private readonly MainWindowAccentColorApplier _accentColorApplier;

    public MainWindowViewModel ViewModel { get; }

    public MainWindow(MainWindowViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = ViewModel;
        WindowHelper.SetNoActivate(this);
        InitializeComponent();
        _accentColorApplier = new MainWindowAccentColorApplier(
            this,
            ViewModel.Settings,
            ViewModel.NotifyAccentColorChanged);
        WindowHelper.SetTopmost(this);

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = int.MinValue / 2;
        CustomWindowChrome.CaptionHeight = 0;

        if (!ViewModel.InitializePresentation(this))
        {
            Close();
        }
    }

    public void UpdateTaskbar() => ViewModel.UpdateTaskbar();

    public void reportBug(object? sender, EventArgs e)
    {
        if (ViewModel.ReportBugCommand.CanExecute(null))
        {
            ViewModel.ReportBugCommand.Execute(null);
        }
    }

    private void openRepository(object? sender, EventArgs e)
    {
        if (ViewModel.OpenRepositoryCommand.CanExecute(null))
        {
            ViewModel.OpenRepositoryCommand.Execute(null);
        }
    }

    public void openLogsFolder(object? sender, EventArgs e)
    {
        if (ViewModel.OpenLogsFolderCommand.CanExecute(null))
        {
            ViewModel.OpenLogsFolderCommand.Execute(null);
        }
    }

    // UI entry points delegate lifetime, debounce and transitions to the coordinator.
    private bool TryShowMediaFlyoutDebounced() =>
        ViewModel.TryShowMediaFlyoutDebounced();

    public Task ShowMediaFlyoutAsync(bool toggleMode = false, bool forceShow = false) =>
        ViewModel.ShowMediaFlyoutAsync(toggleMode, forceShow);

    private void openSettings(object? sender, EventArgs e)
    {
        if (ViewModel.OpenSettingsCommand.CanExecute(null))
        {
            ViewModel.OpenSettingsCommand.Execute(null);
        }
    }

    internal async void UpdateUI()
    {
        await ViewModel.RefreshMediaStateAsync();
        UpdateUILayout();
    }

    internal void UpdateUILayout() // apply the layout state exposed by the ViewModel
    {
        Dispatcher.Invoke(() =>
        {
            MainWindowLayoutState layout = ViewModel.RefreshLayoutState();
            int extraHeight = layout.ExtraHeight;
            Height = layout.WindowHeight;
            Width = layout.WindowWidth;

            this.EnableBackdrop();

            if (layout.IsCompact)
                AdjustCompactLayoutHeight(extraHeight);
            else
                AdjustNormalLayoutHeight(extraHeight);
        });
    }

    private void AdjustCompactLayoutHeight(int extraHeight)
    {
        Dispatcher.BeginInvoke(() =>
        {
            const double singleLineTitleHeight = 18;
            const double compactBaseHeight = 64;
            const double maxExtraTitleHeight = 18;

            double additionalTitleHeight = Math.Max(0, SongTitle.ActualHeight - singleLineTitleHeight);
            double desiredHeight = compactBaseHeight + extraHeight + Math.Min(maxExtraTitleHeight, Math.Ceiling(additionalTitleHeight));

            if (Math.Abs(Height - desiredHeight) > 0.5)
                Height = desiredHeight;
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void AdjustNormalLayoutHeight(int extraHeight)
    {
        Dispatcher.BeginInvoke(() =>
        {
            const double singleLineTitleHeight = 18;
            const double maxExtraTitleHeight = 36;
            const double normalBaseHeight = 112;

            double additionalTitleHeight = Math.Max(0, SongTitle.ActualHeight - singleLineTitleHeight);
            double desiredHeight = normalBaseHeight + extraHeight + Math.Min(maxExtraTitleHeight, Math.Ceiling(additionalTitleHeight));

            if (Math.Abs(Height - desiredHeight) > 0.5)
                Height = desiredHeight;
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }



    private void Seekbar_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel.IsSeekingFromShell) return;

        Slider slider = (Slider)sender;
        System.Windows.Point clickPosition = e.GetPosition(slider);
        double thumbWidth = slider.Template.FindName("Thumb", slider) is Thumb thumb ? thumb.ActualWidth : 0;
        double ratio = (clickPosition.X - thumbWidth / 2) / (slider.ActualWidth - thumbWidth);
        ratio = Math.Max(0, Math.Min(1, ratio));
        double targetSeconds = ratio * slider.Maximum;

        ViewModel.BeginSeekFromShell();
        ViewModel.PreviewSeekFromShell(targetSeconds);
    }

    private async void Seekbar_OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        await ViewModel.CommitSeekFromShellAsync(Seekbar.Value);
    }

    private void Seekbar_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!ViewModel.IsSeekingFromShell) return;
        ViewModel.PreviewSeekFromShell(e.NewValue);
    }

    private void CleanupResources() => ViewModel.Dispose();

    protected override void OnClosed(EventArgs e)
    {
        try
        {
            CleanupResources();
        }
        finally
        {
            base.OnClosed(e);
        }
    }

    private void MicaWindow_MouseEnter(object sender, MouseEventArgs e) // keep the flyout open when mouse is over
    {
        _ = ShowMediaFlyoutAsync();
    }

    private void NotifyIconQuit_Click(object sender, RoutedEventArgs e)
    {
        ShutdownApplication();
    }

    private void ShutdownApplication()
    {
        ViewModel.ShutdownApplication();
    }


    private async void MicaWindow_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateUILayout();
        Hide();
        var hwnd = new WindowInteropHelper(this).Handle;
        await ViewModel.OnPresentationLoadedAsync(nIcon, hwnd);
    }

    public void RecreateTaskbarWindow() => ViewModel.RecreateTaskbarWindow();

    private void nIcon_LeftClick(Wpf.Ui.Tray.Controls.NotifyIcon sender, RoutedEventArgs e) // change the behavior of the tray icon
    {
        ViewModel.HandleTrayLeftClick();
    }

    internal void ToggleBlur()
    {
        ViewModel.ApplyBackdropState(this);
    }

    private void MediaFlyoutCloseButton_Click(object sender, RoutedEventArgs e)
    {
        // Use the updated ShowMediaFlyout method with toggle mode to close the flyout
        _ = ShowMediaFlyoutAsync(toggleMode: true);
    }
    internal void ApplyAccentColor(SolidColorBrush? brush, bool notifyOthers = false) { _accentColorApplier.ApplyAccentColor(brush, notifyOthers); }
}
