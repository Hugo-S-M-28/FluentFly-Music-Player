using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed partial class SystemPageViewModel : SettingsPageViewModel
{
    public SystemPageModel PageModel { get; }
    public ColorPickerControlViewModel ColorPicker { get; }

    [ObservableProperty]
    private bool isColorPickerOpen;

    public ObservableCollection<LanguageOption> LanguageOptions { get; } = [];

    [ObservableProperty]
    private LanguageOption? _selectedLanguage;

    [ObservableProperty]
    private Brush accentSwatchBrush = ThemeResourceHelper.GetSecondaryTextSolidBrush();

    public SystemPageViewModel(
        SettingsWindowViewModel shell,
        SystemPageModel pageModel,
        ColorPickerControlViewModel colorPicker) : base(shell)
    {
        PageModel = pageModel;
        ColorPicker = colorPicker;
        Settings.PropertyChanged += OnSettingsPropertyChanged;
        RefreshAccentSwatch();
    }

    [RelayCommand]
    private void ToggleColorPicker()
    {
        IsColorPickerOpen = !IsColorPickerOpen;
    }

    [RelayCommand]
    private void SelectInternalPlayback() =>
        Settings.PlaybackSourceMode = PlaybackSourceMode.InternalPlayer;

    [RelayCommand]
    private void SelectExternalPlayback() =>
        Settings.PlaybackSourceMode = PlaybackSourceMode.ExternalMediaControl;

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserSettings.CustomAccentColorHex))
        {
            RefreshAccentSwatch();
        }
    }

    private void RefreshAccentSwatch()
    {
        AccentSwatchBrush = AccentColorResolver.TryParseCustomAccent(
            Settings.CustomAccentColorHex,
            out SolidColorBrush? brush) && brush != null
            ? brush
            : ThemeResourceHelper.GetSecondaryTextSolidBrush();
    }

    public override void Dispose()
    {
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        base.Dispose();
    }
}
