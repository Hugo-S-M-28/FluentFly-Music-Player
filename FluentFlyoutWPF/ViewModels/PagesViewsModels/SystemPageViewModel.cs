using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed partial class SystemPageViewModel : SettingsPageViewModel
{
    [ObservableProperty]
    private bool isColorPickerOpen;

    public ObservableCollection<LanguageOption> LanguageOptions { get; } = [];
    public ColorPickerControlViewModel ColorPicker { get; }

    [ObservableProperty]
    private LanguageOption? _selectedLanguage;

    [ObservableProperty]
    private Brush accentSwatchBrush = Brushes.Gray;

    public SystemPageViewModel(
        SettingsWindowViewModel shell,
        ColorPickerControlViewModel colorPicker) : base(shell)
    {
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
        if (AccentColorResolver.TryParseCustomAccent(Settings.CustomAccentColorHex, out var brush) &&
            brush is not null)
        {
            AccentSwatchBrush = brush;
        }
    }

    public override void Dispose()
    {
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        base.Dispose();
    }
}
