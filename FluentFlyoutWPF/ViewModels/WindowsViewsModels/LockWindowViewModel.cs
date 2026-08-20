using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Models.WindowsModels;
using System.Windows;
using System.Windows.Media;

using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

public partial class LockWindowViewModel : ObservableObject
{
    private readonly ISettingsService _settingsService;
    public LockWindowModel WindowModel { get; }

    public LockWindowViewModel(ISettingsService settingsService, LockWindowModel windowModel)
    {
        _settingsService = settingsService;
        WindowModel = windowModel;
    }

    public UserSettings Settings => _settingsService.Current;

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
    private Brush notificationForeground = ThemeResourceHelper.GetPrimaryTextBrush();

    public void UpdateState(string status, bool isOn)
    {
        StatusText = status;
        IsLockOn = isOn;
        var state = WindowModel.CalculateVisualState(isOn, Settings.LockKeysBoldUi);
        StatusFontWeight = state.UseMediumFontWeight ? FontWeights.Medium : FontWeights.Normal;
        IndicatorOpacity = state.IndicatorOpacity;
        IndicatorWidth = state.IndicatorWidth;
        ShackleAngle = state.ShackleAngle;
        UseAnimation = Settings.LockKeysAnimated;
        NotificationForeground = ThemeResourceHelper.GetPrimaryTextBrush();
    }
}
