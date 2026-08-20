using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Services;
using MicaWPF.Controls;

namespace FluentFlyout.Tests;

internal sealed class TestUiScheduler : IUiScheduler
{
    public IDisposable Schedule(TimeSpan delay, Action callback) => EmptyDisposable.Instance;
    public IDisposable SchedulePeriodic(TimeSpan interval, Action callback) => EmptyDisposable.Instance;

    private sealed class EmptyDisposable : IDisposable
    {
        public static readonly EmptyDisposable Instance = new();
        public void Dispose() { }
    }
}

internal sealed class TestUiDispatcher : IUiDispatcher
{
    public void Invoke(Action action) => action();
    public Task InvokeAsync(Action action)
    {
        action();
        return Task.CompletedTask;
    }
}

internal sealed class TestFlyoutAnimationService : IFlyoutAnimationService
{
    public int GetDuration() => 0;
    public void Open(MicaWindow window, bool alwaysBottom = false, MonitorUtil.MonitorInfo? monitor = null) { }
    public void Close(MicaWindow window, bool alwaysBottom = false, MonitorUtil.MonitorInfo? monitor = null) { }
}

internal sealed class TestAppNavigationService : IAppNavigationService
{
    public SettingsSection? LastSettingsSection { get; private set; }
    public void OpenSettings(SettingsSection section = SettingsSection.Home) => LastSettingsSection = section;
    public void OpenEditTrack(FluentFlyoutWPF.Models.TrackModel track, EditTrackMode mode = EditTrackMode.Full) { }
    public void OpenEqualizer() { }
    public void OpenLibraryManager() { }
}

internal sealed class TestAcrylicSupportService : IAcrylicSupportService
{
    public bool IsSupported { get; set; } = true;
    public string? FailureMessage { get; set; }
    public event EventHandler? SupportChanged;

    public void RaiseChanged() => SupportChanged?.Invoke(this, EventArgs.Empty);
}
