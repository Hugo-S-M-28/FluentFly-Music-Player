using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using System;
using System.ComponentModel;
using System.Windows.Media;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

#region Taskbar Visualizer Control ViewModel

public partial class TaskbarVisualizerControlViewModel : ObservableObject, IDisposable
{
    #region Dependencies & Lifetime

    private readonly IAppNavigationService? _navigationService;
    private readonly ISettingsService _settingsService;
    private readonly Visualizer? _visualizer;
    private readonly IMessenger _messenger;
    private bool _isActive;

    public TaskbarVisualizerControlModel ControlModel { get; }

    #endregion

    #region Public Observables & Events

    public event EventHandler? VisualRefreshRequested;

    [ObservableProperty]
    private ImageSource? backdropImage;

    public UserSettings Settings => _settingsService.Current;

    public bool IsClickable => Settings.TaskbarVisualizerClickable;
    public bool HasContent => Settings.TaskbarVisualizerHasContent;
    public ImageSource? VisualizerSource => _visualizer?.Bitmap;

    #endregion

    #region Constructors

    public TaskbarVisualizerControlViewModel(
        IAppNavigationService navigationService,
        ISettingsService settingsService,
        Visualizer visualizer,
        IMessenger messenger,
        TaskbarVisualizerControlModel controlModel)
    {
        _navigationService = navigationService;
        _settingsService = settingsService;
        _visualizer = visualizer;
        _messenger = messenger;
        ControlModel = controlModel;
    }

    public TaskbarVisualizerControlViewModel(
        IAppNavigationService navigationService,
        ISettingsService settingsService,
        IMessenger messenger,
        TaskbarVisualizerControlModel controlModel)
    {
        _navigationService = navigationService;
        _settingsService = settingsService;
        _messenger = messenger;
        ControlModel = controlModel;
    }

    #endregion

    #region Lifecycle & Activation

    public void Activate()
    {
        if (_isActive)
        {
            return;
        }

        _isActive = true;
        Settings.PropertyChanged += OnSettingsPropertyChanged;

        _messenger.Register<ThemeChangedMessage>(this, static (recipient, _) =>
        {
            ((TaskbarVisualizerControlViewModel)recipient).VisualRefreshRequested?.Invoke(recipient, EventArgs.Empty);
        });

        _messenger.Register<UpdateAccentColorMessage>(this, static (recipient, _) =>
        {
            var vm = (TaskbarVisualizerControlViewModel)recipient;
            vm.VisualRefreshRequested?.Invoke(vm, EventArgs.Empty);
            vm.OnPropertyChanged(nameof(VisualizerSource));
        });

        ApplyVisualizerEnabled(Settings.TaskbarVisualizerEnabled);
        OnPropertyChanged(nameof(VisualizerSource));
    }

    public void Deactivate()
    {
        if (!_isActive)
        {
            return;
        }

        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        _messenger.UnregisterAll(this);
        _isActive = false;
    }

    #endregion

    #region Background & Settings Synchronization

    public void UpdateBackground(ImageSource? image)
    {
        BackdropImage = image;
    }

    private void OnSettingsPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(UserSettings.TaskbarVisualizerClickable) or
            nameof(UserSettings.TaskbarVisualizerHasContent))
        {
            OnPropertyChanged(nameof(IsClickable));
            OnPropertyChanged(nameof(HasContent));
        }

        if (e.PropertyName == nameof(UserSettings.TaskbarVisualizerEnabled))
        {
            ApplyVisualizerEnabled(Settings.TaskbarVisualizerEnabled);
            OnPropertyChanged(nameof(VisualizerSource));
        }

        if (e.PropertyName is nameof(UserSettings.MediaFlyoutBackgroundBlur) or
            nameof(UserSettings.MediaFlyoutAcrylicWindowEnabled) or
            nameof(UserSettings.AcrylicBlurOpacity))
        {
            VisualRefreshRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ApplyVisualizerEnabled(bool enabled)
    {
        if (_visualizer is null)
        {
            return;
        }

        if (enabled)
        {
            _visualizer.Start();
        }
        else if (!_visualizer.ShouldBeRunning)
        {
            _visualizer.Stop();
        }
    }

    #endregion

    #region Commands

    [RelayCommand]
    private void OpenSettings()
    {
        if (!IsClickable || !HasContent)
        {
            return;
        }

        _navigationService?.OpenSettings(SettingsSection.TaskbarVisualizer);
    }

    #endregion

    #region Disposal

    public void Dispose()
    {
        Deactivate();
        GC.SuppressFinalize(this);
    }

    #endregion
}

#endregion
