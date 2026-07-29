using CommunityToolkit.Mvvm.Messaging;
using FluentFlyout.Windows;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.Windows;
using System.Runtime.CompilerServices;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class LifecycleCollectionTests
{
    [Fact]
    public void ColorPicker_AfterDeactivate_IsCollectable()
    {
        var messenger = new StrongReferenceMessenger();
        WeakReference reference = CreateColorPickerReference(messenger);

        ForceCollection();

        Assert.False(reference.IsAlive);
    }

    [Fact]
    public void TaskbarWidget_AfterDispose_IsCollectable()
    {
        var messenger = new StrongReferenceMessenger();
        WeakReference reference = CreateTaskbarWidgetReference(messenger);

        ForceCollection();

        Assert.False(reference.IsAlive);
    }

    [Fact]
    public void TaskbarVisualizer_AfterDispose_IsCollectable()
    {
        var messenger = new StrongReferenceMessenger();
        WeakReference reference = CreateTaskbarVisualizerReference(messenger);

        ForceCollection();

        Assert.False(reference.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateColorPickerReference(IMessenger messenger)
    {
        var viewModel = new ColorPickerControlViewModel(messenger);
        viewModel.Activate();
        viewModel.Deactivate();
        return new WeakReference(viewModel);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateTaskbarWidgetReference(IMessenger messenger)
    {
        var viewModel = new TaskbarWidgetControlViewModel(
            new FakePlaybackService(),
            new FakePlaybackSourceResolver(),
            new LifecycleSettingsService(),
            messenger);
        viewModel.Activate();
        viewModel.Dispose();
        return new WeakReference(viewModel);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateTaskbarVisualizerReference(IMessenger messenger)
    {
        var viewModel = new TaskbarVisualizerControlViewModel(
            new NoopWindowManager(),
            new LifecycleSettingsService(),
            messenger);
        viewModel.Activate();
        viewModel.Dispose();
        return new WeakReference(viewModel);
    }

    private static void ForceCollection()
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
    }

    private sealed class LifecycleSettingsService : ISettingsService
    {
        public UserSettings Current { get; } = new();
        public void Save()
        {
        }
    }

    private sealed class NoopWindowManager : IWindowManager
    {
        public void ShowSettings(string? navigationPage = null)
        {
        }

        public void NavigateSettings(Type pageType)
        {
        }

        public void ShowEditTrack(TrackModel track, bool lyricsOnly = false)
        {
        }

        public void ShowEqualizer()
        {
        }

        public void ShowManageLibrary()
        {
        }

        public TaskbarWindow ShowTaskbarWindow() =>
            throw new NotSupportedException();

        public TaskbarWindow RecreateTaskbarWindow() =>
            throw new NotSupportedException();

        public NextUpWindow CreateNextUp(NextUpPresentation presentation) =>
            throw new NotSupportedException();

        public LockWindow GetOrCreateLockWindow() =>
            throw new NotSupportedException();
    }
}
