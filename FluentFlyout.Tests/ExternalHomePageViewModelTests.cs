using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Input;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using Xunit;

namespace FluentFlyout.Tests;

public class ExternalHomePageViewModelTests
{
    [Fact]
    public void Player_ExposesExplicitShuffleCommandsUsedByExternalHomePage()
    {
        Assert.True(typeof(ICommand).IsAssignableFrom(
            typeof(NowPlayingViewModel).GetProperty("PlayShuffledCommand")?.PropertyType));
        Assert.True(typeof(ICommand).IsAssignableFrom(
            typeof(NowPlayingViewModel).GetProperty("PlayInOrderCommand")?.PropertyType));
    }

    [Fact]
    public async Task Activate_LoadsSessionsAndSelectsCatalogSession()
    {
        var selected = CreateSession("Spotify", isSelected: true);
        var catalog = new FakeCatalog([selected]) { SelectedSessionId = selected.SessionId };
        var viewModel = CreateViewModel(catalog);

        await viewModel.ActivateCommand.ExecuteAsync(null);

        Assert.True(catalog.IsActive);
        Assert.True(viewModel.HasSessions);
        Assert.Same(selected, viewModel.SelectedSession);
        Assert.True(viewModel.HasSelectedSession);

        viewModel.DeactivateCommand.Execute(null);
        Assert.False(catalog.IsActive);
    }

    [Fact]
    public async Task Activate_WithNoSessions_ShowsEmptyStateWithoutError()
    {
        var catalog = new FakeCatalog([]);
        var viewModel = CreateViewModel(catalog);

        await viewModel.ActivateCommand.ExecuteAsync(null);

        Assert.False(viewModel.HasSessions);
        Assert.Null(viewModel.SelectedSession);
        Assert.False(viewModel.HasLoadError);
        Assert.NotEmpty(viewModel.SuggestedApps);
        Assert.True(viewModel.ShowEmptyState);
        Assert.False(viewModel.ShowLoadErrorState);
    }

    [Fact]
    public async Task Activate_WhenCatalogFails_SetsLoadError()
    {
        var catalog = new FakeCatalog([]) { Error = new InvalidOperationException("test") };
        var viewModel = CreateViewModel(catalog);

        await viewModel.ActivateCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasLoadError);
        Assert.False(viewModel.IsLoading);
        Assert.True(viewModel.ShowLoadErrorState);
        Assert.False(viewModel.ShowEmptyState);
    }

    [Fact]
    public async Task Refresh_WhenCatalogFails_PreservesExistingSessionsAndShowsBanner()
    {
        var session = CreateSession("Spotify", isSelected: true);
        var catalog = new FakeCatalog([session]) { SelectedSessionId = session.SessionId };
        var viewModel = CreateViewModel(catalog);
        await viewModel.ActivateCommand.ExecuteAsync(null);

        catalog.Error = new COMException("Device not ready", unchecked((int)0x80070015));
        await viewModel.RefreshCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasSessions);
        Assert.Single(viewModel.Applications);
        Assert.True(viewModel.HasLoadError);
        Assert.True(viewModel.ShowLoadErrorBanner);
        Assert.False(viewModel.ShowLoadErrorState);
    }

    [Fact]
    public async Task Activate_WhenRefreshIsCanceled_DoesNotSetLoadError()
    {
        var catalog = new FakeCatalog([])
        {
            Error = new OperationCanceledException(new CancellationToken(canceled: true))
        };
        var viewModel = CreateViewModel(catalog);

        await viewModel.ActivateCommand.ExecuteAsync(null);

        Assert.False(viewModel.HasLoadError);
        Assert.False(viewModel.IsLoading);
    }

    [Fact]
    public async Task SelectingSession_RequestsManualCatalogSelection()
    {
        var first = CreateSession("Spotify");
        var second = CreateSession("VLC");
        var catalog = new FakeCatalog([first, second]);
        var viewModel = CreateViewModel(catalog);
        await viewModel.ActivateCommand.ExecuteAsync(null);

        viewModel.SelectedSession = second;

        Assert.Equal(second.SessionId, catalog.SelectedSessionId);
        Assert.True(catalog.IsManualSelectionActive);
    }

    [Theory]
    [InlineData(1680, 1000, false, false)]
    [InlineData(900, 800, true, false)]
    [InlineData(620, 800, true, true)]
    public void UpdateLayout_SelectsResponsivePresentation(
        double width,
        double height,
        bool expectedCompact,
        bool expectedNarrow)
    {
        var viewModel = CreateViewModel(new FakeCatalog([]));

        viewModel.UpdateLayout(width, height);

        Assert.Equal(expectedCompact, viewModel.Layout.IsCompact);
        Assert.Equal(expectedNarrow, viewModel.Layout.IsNarrow);
        Assert.InRange(viewModel.Layout.ArtworkSize, 168, 440);
        Assert.True(viewModel.Layout.ContentHeight >= 320);
    }

    [Fact]
    public void CalculateLayout_AdaptsSpacingAndHeightForSmallScreen()
    {
        var model = new ExternalHomePageModel();

        ExternalHomePageLayoutState small = model.CalculateLayout(560, 600);
        ExternalHomePageLayoutState large = model.CalculateLayout(1700, 1200);

        Assert.True(small.IsCompact);
        Assert.True(small.IsNarrow);
        Assert.True(small.IsShort);
        Assert.Equal(16, small.PagePadding);
        Assert.False(large.IsCompact);
        Assert.False(large.IsNarrow);
        Assert.False(large.IsShort);
        Assert.True(large.ArtworkSize > small.ArtworkSize);
        Assert.True(large.MaxContentWidth <= 2200);
    }

    [Fact]
    public async Task PageState_TransitionsAccuratelyBasedOnSessionsAndError()
    {
        var session = CreateSession("Spotify", isSelected: true);
        var catalog = new FakeCatalog([session]) { SelectedSessionId = session.SessionId };
        var viewModel = CreateViewModel(catalog);

        Assert.Equal(ExternalHomeState.Empty, viewModel.PageState);

        await viewModel.ActivateCommand.ExecuteAsync(null);
        Assert.Equal(ExternalHomeState.Populated, viewModel.PageState);

        catalog.Error = new InvalidOperationException("Test error");
        await viewModel.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(ExternalHomeState.PopulatedWithError, viewModel.PageState);

        viewModel.Deactivate();
    }

    [Fact]
    public void ViewLifecycleAware_MethodsControlActivationState()
    {
        var catalog = new FakeCatalog([]);
        var viewModel = CreateViewModel(catalog);

        viewModel.OnActivated();
        Assert.True(catalog.IsActive);

        viewModel.OnDeactivated();
        Assert.False(catalog.IsActive);
    }

    [Fact]
    public async Task Lifecycle_AcquiresAndReleasesSharedVisualizerOnce()
    {
        var visualizer = new FakeAudioVisualizerSource();
        var viewModel = CreateViewModel(new FakeCatalog([]), visualizer);

        await viewModel.ActivateCommand.ExecuteAsync(null);
        await viewModel.ActivateCommand.ExecuteAsync(null);

        Assert.Equal(1, visualizer.AddCount);
        Assert.Same(visualizer.ImageSource, viewModel.VisualizerSource);

        viewModel.Deactivate();
        viewModel.Deactivate();

        Assert.Equal(1, visualizer.RemoveCount);
        Assert.Null(viewModel.VisualizerSource);
    }

    [Fact]
    public async Task Lifecycle_StartsAndDisposesPeriodicProgressScheduler()
    {
        var scheduler = new FakeUiScheduler();
        var viewModel = CreateViewModel(new FakeCatalog([]), scheduler: scheduler);

        await viewModel.ActivateCommand.ExecuteAsync(null);
        Assert.Equal(1, scheduler.PeriodicScheduleCount);
        Assert.False(scheduler.LastSubscription?.IsDisposed);

        viewModel.Deactivate();
        Assert.True(scheduler.LastSubscription?.IsDisposed);
    }

    private static ExternalHomePageViewModel CreateViewModel(
        IExternalPlaybackCatalog catalog,
        FakeAudioVisualizerSource? visualizer = null,
        IUiScheduler? scheduler = null)
    {
        var player = (NowPlayingViewModel)RuntimeHelpers.GetUninitializedObject(typeof(NowPlayingViewModel));
        return new ExternalHomePageViewModel(
            new ExternalHomePageModel(),
            player,
            catalog,
            new ImmediateDispatcher(),
            new FakeSystemShellService(),
            new FakePlaybackPresentationRefresher(),
            visualizer ?? new FakeAudioVisualizerSource(),
            scheduler);
    }

    private static ExternalPlaybackSessionInfo CreateSession(string id, bool isSelected = false) =>
        new(
            id,
            id,
            "Title",
            "Artist",
            "Album",
            null,
            null,
            new ExternalPlaybackState(true, false, true, true, TimeSpan.Zero, TimeSpan.FromMinutes(3)),
            CanSeek: true,
            CanShuffle: true,
            CanRepeat: true,
            IsSelected: isSelected);

    private sealed class ImmediateDispatcher : IUiDispatcher
    {
        public void Invoke(Action action) => action();

        public Task InvokeAsync(Action action)
        {
            action();
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSystemShellService : ISystemShellService
    {
        public void RevealInFileExplorer(string filePath) { }
        public void OpenUrl(string url) { }
    }

    private sealed class FakePlaybackPresentationRefresher : IPlaybackPresentationRefresher
    {
        public void RefreshFromServices() { }
    }

    private sealed class FakeAudioVisualizerSource : IAudioVisualizerSource
    {
        public ImageSource ImageSource { get; } = new DrawingImage();
        public int AddCount { get; private set; }
        public int RemoveCount { get; private set; }

        public void AddClient() => AddCount++;
        public void RemoveClient() => RemoveCount++;
    }

    private sealed class FakeCatalog(IReadOnlyList<ExternalPlaybackSessionInfo> sessions) : IExternalPlaybackCatalog
    {
        public event EventHandler? SessionsChanged
        {
            add { }
            remove { }
        }

        public event EventHandler? SelectedSessionChanged
        {
            add { }
            remove { }
        }

        public string? SelectedSessionId { get; set; }
        public bool IsManualSelectionActive { get; private set; }
        public bool IsActive { get; private set; }
        public Exception? Error { get; set; }

        public void Activate() => IsActive = true;
        public void Deactivate() => IsActive = false;

        public Task<IReadOnlyList<ExternalPlaybackSessionInfo>> GetSessionsAsync(CancellationToken cancellationToken)
        {
            if (Error is not null)
                return Task.FromException<IReadOnlyList<ExternalPlaybackSessionInfo>>(Error);
            return Task.FromResult(sessions);
        }

        public bool SelectSession(string sessionId)
        {
            SelectedSessionId = sessionId;
            IsManualSelectionActive = true;
            return true;
        }

        public void ClearSelection()
        {
            SelectedSessionId = null;
            IsManualSelectionActive = false;
        }
    }

    private sealed class FakeUiScheduler : IUiScheduler
    {
        public int PeriodicScheduleCount { get; private set; }
        public FakeSubscription? LastSubscription { get; private set; }

        public IDisposable Schedule(TimeSpan delay, Action callback) => new FakeSubscription();

        public IDisposable SchedulePeriodic(TimeSpan interval, Action callback)
        {
            PeriodicScheduleCount++;
            var subscription = new FakeSubscription();
            LastSubscription = subscription;
            return subscription;
        }

        public sealed class FakeSubscription : IDisposable
        {
            public bool IsDisposed { get; private set; }
            public void Dispose() => IsDisposed = true;
        }
    }
}
