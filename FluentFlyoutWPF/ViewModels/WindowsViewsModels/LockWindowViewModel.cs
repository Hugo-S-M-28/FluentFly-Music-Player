using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;
using System.Windows;
using System.Windows.Media;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

public partial class LockWindowViewModel : ObservableObject
{
    private readonly ISettingsService _settingsService;
    private long _visualStateRevision;

    public LockWindowViewModel(ISettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    public FluentFlyoutWPF.ViewModels.UserSettings Settings => _settingsService.Current;

    [ObservableProperty]
    private string statusText = string.Empty;

    [ObservableProperty]
    private bool isLockOn;

    [ObservableProperty]
    private FontWeight statusFontWeight = FontWeights.Normal;

    [ObservableProperty]
    private double indicatorOpacity = 0.2;

    [ObservableProperty]
    private double indicatorWidth = 36;

    [ObservableProperty]
    private double shackleAngle = 25;

    [ObservableProperty]
    private bool useAnimation;

    [ObservableProperty]
    private Brush notificationForeground = Brushes.White;

    [ObservableProperty]
    private LockWindowVisualState visualState = LockWindowVisualState.Default;

    public void UpdateState(
        string status,
        bool isOn,
        int animationDuration = 0)
    {
        StatusText = status;
        IsLockOn = isOn;
        StatusFontWeight = Settings.LockKeysBoldUi ? FontWeights.Medium : FontWeights.Normal;
        IndicatorOpacity = isOn ? 1.0 : 0.2;
        IndicatorWidth = isOn ? 60.0 : 36.0;
        ShackleAngle = isOn ? 0.0 : 25.0;
        UseAnimation = Settings.LockKeysAnimated;
        NotificationForeground = ThemeResourceHelper.GetPrimaryTextBrush();
        VisualState = LockWindowModel.CreateVisualState(
            isOn,
            UseAnimation,
            animationDuration,
            ++_visualStateRevision);
    }
}
