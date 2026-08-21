using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Media;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

#region System Page ViewModel

public sealed partial class SystemPageViewModel : SettingsPageViewModel
{
    #region Dependencies & Observables

    public SystemPageModel PageModel { get; }
    public ColorPickerControlViewModel ColorPicker { get; }

    [ObservableProperty]
    private bool isColorPickerOpen;

    public ObservableCollection<LanguageOption> LanguageOptions { get; } = [];

    [ObservableProperty]
    private LanguageOption? _selectedLanguage;

    [ObservableProperty]
    private Brush accentSwatchBrush = ThemeResourceHelper.GetSecondaryTextSolidBrush();

    #endregion

    #region Constructor & Initialization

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

    #endregion

    #region Color Picker & Accent Commands

    [RelayCommand]
    private void ToggleColorPicker()
    {
        IsColorPickerOpen = !IsColorPickerOpen;
    }

    private void RefreshAccentSwatch()
    {
        AccentSwatchBrush =
            AccentColorResolver.TryParseCustomAccent(
                Settings.CustomAccentColorHex,
                out SolidColorBrush? brush) && brush != null
                ? brush
                : ThemeResourceHelper.GetSecondaryTextSolidBrush();
    }

    #endregion

    #region Playback Mode Selection Commands

    [RelayCommand]
    private void SelectInternalPlayback() =>
        Settings.PlaybackSourceMode = PlaybackSourceMode.InternalPlayer;

    [RelayCommand]
    private void SelectExternalPlayback() =>
        Settings.PlaybackSourceMode = PlaybackSourceMode.ExternalMediaControl;

    #endregion

    #region Event Handlers & Disposal

    private void OnSettingsPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserSettings.CustomAccentColorHex))
        {
            RefreshAccentSwatch();
        }
    }

    public override void Dispose()
    {
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        base.Dispose();
    }

    #endregion
}

#endregion
