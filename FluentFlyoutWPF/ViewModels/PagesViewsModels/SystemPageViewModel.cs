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

    #endregion

    #region Constructor & Initialization

    public SystemPageViewModel(
        SettingsWindowViewModel shell,
        SystemPageModel pageModel,
        ColorPickerControlViewModel colorPicker) : base(shell)
    {
        PageModel = pageModel;
        ColorPicker = colorPicker;
    }

    #endregion

    #region Color Picker & Accent Commands

    [RelayCommand]
    private void ToggleColorPicker()
    {
        IsColorPickerOpen = !IsColorPickerOpen;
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
}

#endregion
