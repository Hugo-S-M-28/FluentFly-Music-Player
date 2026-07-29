using System.ComponentModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Messages;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

public partial class TaskbarVisualizerControlViewModel : ObservableObject, IDisposable
{
    private readonly IWindowManager? _windowManager;
    private readonly ISettingsService _settingsService;
    private readonly Visualizer? _visualizer;
    private readonly IMessenger _messenger;
    private bool _isActive;
    private bool _isDisposed;

    public UserSettings Settings => _settingsService.Current;

    public bool IsClickable => Settings.TaskbarVisualizerClickable;
    public bool HasContent => Settings.TaskbarVisualizerHasContent;
    public ImageSource? VisualizerSource => _visualizer?.Bitmap;

    public event EventHandler? VisualRefreshRequested;

    [ObservableProperty]
    private ImageSource? backdropImage;

    public TaskbarVisualizerControlViewModel(
        IWindowManager windowManager,
        ISettingsService settingsService,
        Visualizer visualizer,
        IMessenger messenger)
    {
        _windowManager = windowManager;
        _settingsService = settingsService;
        _visualizer = visualizer;
        _messenger = messenger;
    }

    public TaskbarVisualizerControlViewModel(
        IWindowManager windowManager,
        ISettingsService settingsService,
        IMessenger messenger)
    {
        _windowManager = windowManager;
        _settingsService = settingsService;
        _messenger = messenger;
    }

    public TaskbarVisualizerControlViewModel()
    {
        _settingsService = new DesignSettingsService();
        _messenger = new StrongReferenceMessenger();
    }

    public void Activate()
    {
        if (_isActive || _isDisposed)
        {
            return;
        }

        _isActive = true;
        Settings.PropertyChanged += OnSettingsPropertyChanged;
        _messenger.Register<ThemeChangedMessage>(this, static (recipient, _) =>
        {
            ((TaskbarVisualizerControlViewModel)recipient).VisualRefreshRequested?.Invoke(recipient, EventArgs.Empty);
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

    public void UpdateBackground(ImageSource? image)
    {
        BackdropImage = image;
    }

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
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

    [RelayCommand]
    private void OpenSettings()
    {
        if (!IsClickable || !HasContent)
        {
            return;
        }

        _windowManager?.ShowSettings("TaskbarVisualizerPage");
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        Deactivate();
        _isDisposed = true;
        BackdropImage = null;
        VisualRefreshRequested = null;
        GC.SuppressFinalize(this);
    }

    private sealed class DesignSettingsService : ISettingsService
    {
        public UserSettings Current { get; } = new();
        public void Save()
        {
        }
    }
}

// Alias for backwards compatibility during migration
public class TaskbarVisualizerViewModel : TaskbarVisualizerControlViewModel
{
    public TaskbarVisualizerViewModel(
        IWindowManager windowManager,
        ISettingsService settingsService,
        Visualizer visualizer,
        IMessenger messenger)
        : base(windowManager, settingsService, visualizer, messenger)
    {
    }

    public TaskbarVisualizerViewModel(
        IWindowManager windowManager,
        ISettingsService settingsService,
        IMessenger messenger)
        : base(windowManager, settingsService, messenger)
    {
    }

    public TaskbarVisualizerViewModel() : base()
    {
    }
}
