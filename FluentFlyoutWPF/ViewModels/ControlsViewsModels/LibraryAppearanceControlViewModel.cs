using System;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

public partial class LibraryAppearanceControlViewModel : ObservableObject
{
    private readonly LibraryAppearanceControlModel _model;
    private readonly ISettingsService _settingsService;

    public LibraryAppearanceControlViewModel(
        LibraryAppearanceControlModel model,
        ISettingsService settingsService)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));

        ResetAppearanceCommand = new RelayCommand(ResetAppearance);
    }

    public double GridItemSize
    {
        get => _settingsService.Current.LibraryGridItemSize;
        set
        {
            double clamped = _model.ClampGridItemSize(value);
            if (Math.Abs(_settingsService.Current.LibraryGridItemSize - clamped) > 0.01)
            {
                _settingsService.Current.LibraryGridItemSize = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsModified));
            }
        }
    }

    public double TrackIconSize
    {
        get => _settingsService.Current.LibraryTrackIconSize;
        set
        {
            double clamped = _model.ClampTrackIconSize(value);
            if (Math.Abs(_settingsService.Current.LibraryTrackIconSize - clamped) > 0.01)
            {
                _settingsService.Current.LibraryTrackIconSize = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsModified));
            }
        }
    }

    public double CornerRadius
    {
        get => _settingsService.Current.LibraryItemCornerRadius;
        set
        {
            double clamped = _model.ClampCornerRadius(value);
            if (Math.Abs(_settingsService.Current.LibraryItemCornerRadius - clamped) > 0.01)
            {
                _settingsService.Current.LibraryItemCornerRadius = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsModified));
            }
        }
    }

    public bool IsModified => _model.IsModified(GridItemSize, TrackIconSize, CornerRadius);

    public ICommand ResetAppearanceCommand { get; }

    public void ResetAppearance()
    {
        GridItemSize = LibraryAppearanceRules.DefaultGridItemSize;
        TrackIconSize = LibraryAppearanceRules.DefaultTrackIconSize;
        CornerRadius = LibraryAppearanceRules.DefaultCornerRadius;
    }
}
