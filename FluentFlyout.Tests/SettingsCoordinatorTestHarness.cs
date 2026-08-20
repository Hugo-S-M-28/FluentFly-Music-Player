using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Services.Coordinators;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using Windows.Media.Control;
using WindowsMediaController;
using static WindowsMediaController.MediaManager;

namespace FluentFlyout.Tests;

internal static class SettingsCoordinatorTestHarness
{
    public static SettingsChangeCoordinator Create(
        UserSettings settings,
        IMessenger? messenger = null)
    {
        var coordinator = new SettingsChangeCoordinator(
            new TestSettingsService(settings),
            new FakePlaybackService(),
            new NoopExternalMediaService(),
            messenger ?? WeakReferenceMessenger.Default,
            new ImmediateDispatcher(),
            new NoopThemeService());
        coordinator.Start();
        return coordinator;
    }

    private sealed class TestSettingsService(UserSettings settings) : ISettingsService
    {
        public UserSettings Current { get; } = settings;
        public void Save() { }
    }

    private sealed class ImmediateDispatcher : IUiDispatcher
    {
        public void Invoke(Action action) => action();
        public Task InvokeAsync(Action action)
        {
            action();
            return Task.CompletedTask;
        }
    }

    private sealed class NoopThemeService : IThemeService
    {
        public void ApplyTheme(int theme) { }
        public void RefreshTaskbarWidget() { }
    }

    private sealed class NoopExternalMediaService : IExternalMediaService
    {
        public MediaManager? MediaManager => null;
        public event Action<MediaSession, GlobalSystemMediaTransportControlsSessionMediaProperties>? MediaPropertyChanged
        {
            add { }
            remove { }
        }
        public event Action<MediaSession, GlobalSystemMediaTransportControlsSessionPlaybackInfo?>? PlaybackStateChanged
        {
            add { }
            remove { }
        }
        public event Action<MediaSession, GlobalSystemMediaTransportControlsSessionTimelineProperties>? TimelinePropertyChanged
        {
            add { }
            remove { }
        }
        public event Action<MediaSession>? SessionClosed
        {
            add { }
            remove { }
        }
        public void Initialize() { }
        public void UpdateStateFromSettings() { }
        public void Start() { }
        public void Stop() { }
        public MediaSession? GetPreferredSession() => null;
        public bool IsInternalSession(MediaSession session) => false;
        public bool IsSessionPlaying(MediaSession? session) => false;
        public Task PauseOtherSessions(MediaSession currentMediaSession) => Task.CompletedTask;
        public void Dispose() { }
    }
}
