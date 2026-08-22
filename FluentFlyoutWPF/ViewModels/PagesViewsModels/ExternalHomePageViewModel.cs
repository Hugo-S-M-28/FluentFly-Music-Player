using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Services;
using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public enum ExternalHomeState
{
    Loading,
    Error,
    Empty,
    Populated,
    PopulatedWithError
}

public partial class ExternalHomePageViewModel : ObservableObject, IViewLifecycleAware, IDisposable
{
    #region External Media Dependencies & Initialization Lifecycle

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly IExternalPlaybackCatalog _catalog;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly ISystemShellService _systemShellService;
    private readonly IPlaybackPresentationRefresher _playbackPresentationRefresher;
    private readonly IAudioVisualizerSource _visualizer;
    private readonly IUiScheduler _uiScheduler;
    private IDisposable? _progressSubscription;
    private CancellationTokenSource? _refreshCts;
    private bool _isActive;
    private bool _isApplyingCatalogState;

    public ExternalHomePageViewModel(
        ExternalHomePageModel model,
        NowPlayingViewModel player,
        IExternalPlaybackCatalog catalog,
        IUiDispatcher uiDispatcher,
        ISystemShellService systemShellService,
        IPlaybackPresentationRefresher playbackPresentationRefresher,
        IAudioVisualizerSource visualizer,
        IUiScheduler? uiScheduler = null)
    {
        Model = model;
        Player = player;
        _catalog = catalog;
        _uiDispatcher = uiDispatcher;
        _systemShellService = systemShellService;
        _playbackPresentationRefresher = playbackPresentationRefresher;
        _visualizer = visualizer;
        _uiScheduler = uiScheduler ?? new UiScheduler(uiDispatcher);
        Layout = ProjectLayout(Model.CalculateLayout(1200, 800));
        UpdatePageState();
    }

    #endregion

    #region External Session State & Derived Visibility Properties

    public ExternalHomePageModel Model { get; }
    public NowPlayingViewModel Player { get; }
    public BulkObservableCollection<ExternalPlaybackSessionInfo> Applications { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedSession))]
    private ExternalPlaybackSessionInfo? selectedSession;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    [NotifyPropertyChangedFor(nameof(ShowInitialLoadingState))]
    [NotifyPropertyChangedFor(nameof(ShowLoadErrorState))]
    [NotifyPropertyChangedFor(nameof(ShowLoadErrorBanner))]
    private bool hasSessions;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    [NotifyPropertyChangedFor(nameof(ShowInitialLoadingState))]
    [NotifyPropertyChangedFor(nameof(ShowLoadErrorState))]
    private bool isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    [NotifyPropertyChangedFor(nameof(ShowLoadErrorState))]
    [NotifyPropertyChangedFor(nameof(ShowLoadErrorBanner))]
    private bool hasLoadError;

    [ObservableProperty]
    private ExternalHomeState pageState = ExternalHomeState.Loading;

    [ObservableProperty]
    private bool isManualSelectionActive;

    [ObservableProperty]
    private bool isCompact;

    [ObservableProperty]
    private ExternalHomePageLayout layout;

    [ObservableProperty]
    private ImageSource? visualizerSource;

    public bool HasSelectedSession => SelectedSession is not null;
    public bool ShowEmptyState => !HasSessions && !IsLoading && !HasLoadError;
    public bool ShowInitialLoadingState => !HasSessions && IsLoading;
    public bool ShowLoadErrorState => !HasSessions && !IsLoading && HasLoadError;
    public bool ShowLoadErrorBanner => HasSessions && HasLoadError;

    public ObservableCollection<SuggestedAppPresentation> SuggestedApps { get; } = [];

    partial void OnHasSessionsChanged(bool value) => UpdatePageState();
    partial void OnIsLoadingChanged(bool value) => UpdatePageState();
    partial void OnHasLoadErrorChanged(bool value) => UpdatePageState();

    private void UpdatePageState()
    {
        if (IsLoading && !HasSessions)
            PageState = ExternalHomeState.Loading;
        else if (HasLoadError && !HasSessions)
            PageState = ExternalHomeState.Error;
        else if (!HasSessions)
            PageState = ExternalHomeState.Empty;
        else if (HasLoadError)
            PageState = ExternalHomeState.PopulatedWithError;
        else
            PageState = ExternalHomeState.Populated;
    }

    public void OnActivated() => Activate();
    public void OnDeactivated() => Deactivate();
    public void OnClosed() => Deactivate();

    #endregion

    #region Adaptive Layout Geometry Calculation

    public void UpdateLayout(double availableWidth, double availableHeight)
    {
        Layout = ProjectLayout(Model.CalculateLayout(availableWidth, availableHeight));
        IsCompact = Layout.IsCompact;
    }

    private static ExternalHomePageLayout ProjectLayout(ExternalHomePageLayoutState state) => new(
        state.IsCompact,
        state.IsNarrow,
        state.IsShort,
        state.SessionColumnWidth,
        ToGridLength(state.SessionColumnDefinitionWidth),
        ToGridLength(state.DetailColumnWidth),
        state.SessionRowHeight,
        ToGridLength(state.SessionRowDefinitionHeight),
        state.PagePadding,
        ToThickness(state.PageMargin),
        state.ArtworkSize,
        ToThickness(state.CardPaddingThickness),
        state.HeaderIconSize,
        state.HeaderTitleSize,
        state.PlayerTitleSize,
        state.ContentHeight,
        state.MaxContentWidth,
        state.SessionListRow,
        state.SessionListColumn,
        state.SessionListRowSpan,
        ToThickness(state.SessionListMargin),
        state.DetailRow,
        state.DetailColumn,
        state.DetailRowSpan,
        ToGridLength(state.DetailArtworkRowHeight),
        ToGridLength(state.DetailInfoRowHeight),
        ToGridLength(state.DetailArtworkColumnWidth),
        ToGridLength(state.DetailInfoColumnWidth),
        state.DetailArtworkHorizontalAlignment switch
        {
            LayoutHorizontalAlignment.Center => HorizontalAlignment.Center,
            LayoutHorizontalAlignment.Right => HorizontalAlignment.Right,
            LayoutHorizontalAlignment.Stretch => HorizontalAlignment.Stretch,
            _ => HorizontalAlignment.Left
        },
        state.PlaybackDetailsRow,
        state.PlaybackDetailsColumn,
        ToThickness(state.PlaybackDetailsMargin));

    private static GridLength ToGridLength(LayoutLength length) => length.Unit switch
    {
        LayoutLengthUnit.Star => new GridLength(length.Value, GridUnitType.Star),
        LayoutLengthUnit.Auto => GridLength.Auto,
        _ => new GridLength(length.Value)
    };

    private static Thickness ToThickness(LayoutInsets insets) =>
        new(insets.Left, insets.Top, insets.Right, insets.Bottom);

    #endregion

    #region Suggested Applications & Quick Launchers

    [RelayCommand]
    private void ClearManualSelection()
    {
        _catalog.ClearSelection();
        IsManualSelectionActive = false;
        _playbackPresentationRefresher.RefreshFromServices();
        _ = RefreshSafelyAsync();
    }

    [RelayCommand]
    private void LaunchApp(SuggestedAppPresentation app)
    {
        try
        {
            _systemShellService.OpenUrl(app.ActionUrl);
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to launch suggested app {AppName}", app.Name);
        }
    }

    #endregion

    #region View Activation, SMTC Session Subscription & Async Refresh

    public void Activate()
    {
        _ = ActivateAsync();
    }

    [RelayCommand]
    private Task ActivateAsync()
    {
        if (!_isActive)
        {
            _catalog.Activate();
            _catalog.SessionsChanged += OnCatalogChanged;
            _catalog.SelectedSessionChanged += OnCatalogChanged;
            _isActive = true;
            _visualizer.AddClient();
            VisualizerSource = _visualizer.ImageSource;
            _progressSubscription = _uiScheduler.SchedulePeriodic(
                TimeSpan.FromMilliseconds(250),
                RefreshTimelineProgress);
        }

        return RefreshSafelyAsync();
    }

    [RelayCommand]
    private Task RefreshAsync() => RefreshSafelyAsync();

    [RelayCommand]
    public void Deactivate()
    {
        if (!_isActive)
        {
            return;
        }

        _progressSubscription?.Dispose();
        _progressSubscription = null;
        _catalog.SessionsChanged -= OnCatalogChanged;
        _catalog.SelectedSessionChanged -= OnCatalogChanged;
        _catalog.Deactivate();
        _visualizer.RemoveClient();
        VisualizerSource = null;
        _isActive = false;
        Interlocked.Exchange(ref _refreshCts, null)?.Cancel();
        _uiDispatcher.Invoke(() => IsLoading = false);
    }

    private void RefreshTimelineProgress()
    {
        if (!_isActive)
        {
            return;
        }

        Player?.UpdatePosition();

        if (Applications.Count == 0)
        {
            return;
        }

        for (int index = 0; index < Applications.Count; index++)
        {
            ExternalPlaybackSessionInfo session = Applications[index];
            if (session.Playback.IsPlaying && session.Playback.Duration > TimeSpan.Zero)
            {
                if (SelectedSession != null &&
                    string.Equals(session.SessionId, SelectedSession.SessionId, StringComparison.OrdinalIgnoreCase))
                {
                    TimeSpan newPos = Player?.CurrentPositionTimeSpan ?? TimeSpan.Zero;
                    if (newPos != session.Playback.Position)
                    {
                        var updatedSession = session with
                        {
                            Playback = session.Playback with { Position = newPos }
                        };
                        Applications[index] = updatedSession;
                        _isApplyingCatalogState = true;
                        try
                        {
                            SelectedSession = updatedSession;
                        }
                        finally
                        {
                            _isApplyingCatalogState = false;
                        }
                    }
                }
            }
        }
    }

    partial void OnSelectedSessionChanged(ExternalPlaybackSessionInfo? value)
    {
        if (_isApplyingCatalogState || value is null ||
            string.Equals(value.SessionId, _catalog.SelectedSessionId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_catalog.SelectSession(value.SessionId))
        {
            _playbackPresentationRefresher.RefreshFromServices();
        }
        else
        {
            _ = RefreshSafelyAsync();
        }
    }

    private void OnCatalogChanged(object? sender, EventArgs args) => _ = RefreshSafelyAsync();

    private async Task RefreshSafelyAsync()
    {
        if (!_isActive)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        CancellationToken token = cts.Token;
        CancellationTokenSource? previous = Interlocked.Exchange(ref _refreshCts, cts);
        previous?.Cancel();

        try
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                IsLoading = true;
                HasLoadError = false;
            });

            IReadOnlyList<ExternalPlaybackSessionInfo> sessions =
                await _catalog.GetSessionsAsync(token).ConfigureAwait(false);
            if (token.IsCancellationRequested)
            {
                return;
            }

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (IsCurrentRefresh(cts))
                {
                    ApplySessions(sessions);
                }
            });
        }
        catch (OperationCanceledException)
        {
            // Cancellation is an expected result when a newer catalog refresh
            // supersedes this one or Windows replaces an SMTC session.
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested || !_isActive)
            {
                return;
            }

            Logger.Warn(ex, "Failed to refresh external playback applications");
            await _uiDispatcher.InvokeAsync(() => HasLoadError = true);
        }
        finally
        {
            bool wasCurrentRefresh = ReferenceEquals(Interlocked.CompareExchange(ref _refreshCts, null, cts), cts);
            cts.Dispose();

            if (wasCurrentRefresh && _isActive)
            {
                await _uiDispatcher.InvokeAsync(() => IsLoading = false);
            }
        }
    }

    private bool IsCurrentRefresh(CancellationTokenSource cts) =>
        _isActive && ReferenceEquals(Volatile.Read(ref _refreshCts), cts);

    private void ApplySessions(IReadOnlyList<ExternalPlaybackSessionInfo> sessions)
    {
        var stopwatch = Stopwatch.StartNew();
        _isApplyingCatalogState = true;
        try
        {
            SynchronizeApplications(sessions);

            HasSessions = Applications.Count > 0;
            SelectedSession = Applications.FirstOrDefault(session => session.IsSelected)
                ?? Applications.FirstOrDefault(session =>
                    string.Equals(session.SessionId, _catalog.SelectedSessionId, StringComparison.OrdinalIgnoreCase));
            IsManualSelectionActive = _catalog.IsManualSelectionActive;
            UpdateSuggestedApps();
            Logger.Info("op=ExternalHomeApplySessions sessions={Count} ms={Elapsed:F1}",
                sessions.Count, stopwatch.Elapsed.TotalMilliseconds);
        }
        finally
        {
            _isApplyingCatalogState = false;
        }
    }

    private void SynchronizeApplications(IReadOnlyList<ExternalPlaybackSessionInfo> sessions)
    {
        for (int index = 0; index < sessions.Count; index++)
        {
            ExternalPlaybackSessionInfo incoming = sessions[index];
            if (index < Applications.Count &&
                string.Equals(Applications[index].SessionId, incoming.SessionId, StringComparison.OrdinalIgnoreCase))
            {
                if (Applications[index] != incoming)
                    Applications[index] = incoming;
                continue;
            }

            int existingIndex = -1;
            for (int candidate = index + 1; candidate < Applications.Count; candidate++)
            {
                if (string.Equals(Applications[candidate].SessionId, incoming.SessionId, StringComparison.OrdinalIgnoreCase))
                {
                    existingIndex = candidate;
                    break;
                }
            }

            if (existingIndex >= 0)
            {
                Applications.Move(existingIndex, index);
                if (Applications[index] != incoming)
                    Applications[index] = incoming;
            }
            else
            {
                Applications.Insert(index, incoming);
            }
        }

        while (Applications.Count > sessions.Count)
            Applications.RemoveAt(Applications.Count - 1);
    }

    private void UpdateSuggestedApps()
    {
        var suggestions = new List<SuggestedAppPresentation>(4);

        // 1. Spotify
        bool isSpotifyRunning = Applications.Any(a => 
            a.ApplicationName.Contains("Spotify", StringComparison.OrdinalIgnoreCase) || 
            a.SessionId.Contains("Spotify", StringComparison.OrdinalIgnoreCase));
        if (!isSpotifyRunning)
        {
            suggestions.Add(CreateSuggestion(
                new SuggestedAppModel("Spotify", "spotify:", SuggestedAppIconKind.Music)));
        }

        // 2. VLC Media Player
        bool isVlcRunning = Applications.Any(a => 
            a.ApplicationName.Contains("VLC", StringComparison.OrdinalIgnoreCase) || 
            a.SessionId.Contains("vlc", StringComparison.OrdinalIgnoreCase));
        if (!isVlcRunning)
        {
            suggestions.Add(CreateSuggestion(
                new SuggestedAppModel("VLC Media Player", "vlc:", SuggestedAppIconKind.Video)));
        }

        // 3. YouTube Music
        bool isYtRunning = Applications.Any(a => 
            a.Title.Contains("YouTube Music", StringComparison.OrdinalIgnoreCase) || 
            a.ApplicationName.Contains("YouTube Music", StringComparison.OrdinalIgnoreCase));
        if (!isYtRunning)
        {
            suggestions.Add(CreateSuggestion(
                new SuggestedAppModel("YouTube Music", "https://music.youtube.com", SuggestedAppIconKind.Web)));
        }

        // 4. Windows Media Player (clásico wmplayer.exe, ZuneMusic, y WMP moderno Win11)
        bool isWmpRunning = Applications.Any(a =>
            a.ApplicationName.Contains("Media Player", StringComparison.OrdinalIgnoreCase) ||
            a.ApplicationName.Contains("Reproductor", StringComparison.OrdinalIgnoreCase) ||
            a.ApplicationName.Contains("ZuneMusic", StringComparison.OrdinalIgnoreCase) ||
            a.ApplicationName.Contains("wmplayer", StringComparison.OrdinalIgnoreCase) ||
            a.SessionId.Contains("wmplayer", StringComparison.OrdinalIgnoreCase) ||
            a.SessionId.Contains("ZuneMusic", StringComparison.OrdinalIgnoreCase) ||
            a.SessionId.Contains("Windows.MediaPlayer", StringComparison.OrdinalIgnoreCase))
            || IsProcessRunning("wmplayer");
        if (!isWmpRunning)
        {
            suggestions.Add(CreateSuggestion(
                new SuggestedAppModel(
                    "Windows Media Player",
                    "microsoft-media-player:",
                    SuggestedAppIconKind.MediaPlayer)));
        }

        if (SuggestedApps.Select(app => app.ActionUrl).SequenceEqual(suggestions.Select(app => app.ActionUrl)))
            return;

        SuggestedApps.Clear();
        foreach (SuggestedAppPresentation suggestion in suggestions)
            SuggestedApps.Add(suggestion);
    }

    private static SuggestedAppPresentation CreateSuggestion(SuggestedAppModel model) =>
        new(
            model,
            model.IconKind switch
            {
                SuggestedAppIconKind.Music => SymbolRegular.MusicNote220,
                SuggestedAppIconKind.Video => SymbolRegular.Video24,
                SuggestedAppIconKind.Web => SymbolRegular.Globe24,
                _ => SymbolRegular.Play24
            });

    private static bool IsProcessRunning(string processName)
    {
        try
        {
            var processes = Process.GetProcessesByName(processName);
            bool isRunning = processes.Length > 0;
            foreach (var p in processes)
            {
                p.Dispose();
            }
            return isRunning;
        }
        catch
        {
            return false;
        }
    }

    #endregion

    #region Resource Cleanup & Disposal

    public void Dispose()
    {
        Deactivate();
    }

    #endregion
}

#region Supporting Records & Layout Types

public sealed record SuggestedAppPresentation(
    SuggestedAppModel Model,
    SymbolRegular IconSymbol)
{
    public string Name => Model.Name;
    public string ActionUrl => Model.ActionUrl;
}

public sealed record ExternalHomePageLayout(
    bool IsCompact,
    bool IsNarrow,
    bool IsShort,
    double SessionColumnWidth,
    GridLength SessionColumnDefinitionWidth,
    GridLength DetailColumnWidth,
    double SessionRowHeight,
    GridLength SessionRowDefinitionHeight,
    double PagePadding,
    Thickness PageMargin,
    double ArtworkSize,
    Thickness CardPaddingThickness,
    double HeaderIconSize,
    double HeaderTitleSize,
    double PlayerTitleSize,
    double ContentHeight,
    double MaxContentWidth,
    int SessionListRow,
    int SessionListColumn,
    int SessionListRowSpan,
    Thickness SessionListMargin,
    int DetailRow,
    int DetailColumn,
    int DetailRowSpan,
    GridLength DetailArtworkRowHeight,
    GridLength DetailInfoRowHeight,
    GridLength DetailArtworkColumnWidth,
    GridLength DetailInfoColumnWidth,
    HorizontalAlignment DetailArtworkHorizontalAlignment,
    int PlaybackDetailsRow,
    int PlaybackDetailsColumn,
    Thickness PlaybackDetailsMargin);

#endregion
