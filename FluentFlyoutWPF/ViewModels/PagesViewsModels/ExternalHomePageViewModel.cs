using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Services;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public partial class ExternalHomePageViewModel : ObservableObject, IDisposable
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly IExternalPlaybackCatalog _catalog;
    private readonly IUiDispatcher _uiDispatcher;
    private CancellationTokenSource? _refreshCts;
    private bool _isActive;
    private bool _isApplyingCatalogState;

    public ExternalHomePageViewModel(
        ExternalHomePageModel model,
        NowPlayingViewModel player,
        IExternalPlaybackCatalog catalog,
        IUiDispatcher uiDispatcher)
    {
        Model = model;
        Player = player;
        _catalog = catalog;
        _uiDispatcher = uiDispatcher;
        Layout = Model.CalculateLayout(1200, 800);
    }

    public ExternalHomePageModel Model { get; }
    public NowPlayingViewModel Player { get; }
    public ObservableCollection<ExternalPlaybackSessionInfo> Applications { get; } = [];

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
    private bool isManualSelectionActive;

    [ObservableProperty]
    private bool isCompact;

    [ObservableProperty]
    private ExternalHomePageLayout layout;

    public bool HasSelectedSession => SelectedSession is not null;
    public bool ShowEmptyState => !HasSessions && !IsLoading && !HasLoadError;
    public bool ShowInitialLoadingState => !HasSessions && IsLoading;
    public bool ShowLoadErrorState => !HasSessions && !IsLoading && HasLoadError;
    public bool ShowLoadErrorBanner => HasSessions && HasLoadError;

    public ObservableCollection<SuggestedAppModel> SuggestedApps { get; } = [];

    public void UpdateLayout(double availableWidth, double availableHeight)
    {
        Layout = Model.CalculateLayout(availableWidth, availableHeight);
        IsCompact = Layout.IsCompact;
    }

    [RelayCommand]
    private void ClearManualSelection()
    {
        _catalog.ClearSelection();
        IsManualSelectionActive = false;
        if (System.Windows.Application.Current is not null)
            Player.RefreshFromServices();
        _ = RefreshSafelyAsync();
    }

    [RelayCommand]
    private void LaunchApp(SuggestedAppModel app)
    {
        try
        {
            Process.Start(new ProcessStartInfo(app.ActionUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to launch suggested app {AppName}", app.Name);
        }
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
        }

        return RefreshSafelyAsync();
    }

    [RelayCommand]
    private Task RefreshAsync() => RefreshSafelyAsync();

    [RelayCommand]
    private void Deactivate()
    {
        if (!_isActive)
        {
            return;
        }

        _catalog.SessionsChanged -= OnCatalogChanged;
        _catalog.SelectedSessionChanged -= OnCatalogChanged;
        _catalog.Deactivate();
        _isActive = false;
        Interlocked.Exchange(ref _refreshCts, null)?.Cancel();
        _uiDispatcher.Invoke(() => IsLoading = false);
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
            if (System.Windows.Application.Current is not null)
                Player.RefreshFromServices();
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
        var suggestions = new List<SuggestedAppModel>(4);

        // 1. Spotify
        bool isSpotifyRunning = Applications.Any(a => 
            a.ApplicationName.Contains("Spotify", StringComparison.OrdinalIgnoreCase) || 
            a.SessionId.Contains("Spotify", StringComparison.OrdinalIgnoreCase));
        if (!isSpotifyRunning)
        {
            suggestions.Add(new SuggestedAppModel("Spotify", SymbolRegular.MusicNote220, "spotify:"));
        }

        // 2. VLC Media Player
        bool isVlcRunning = Applications.Any(a => 
            a.ApplicationName.Contains("VLC", StringComparison.OrdinalIgnoreCase) || 
            a.SessionId.Contains("vlc", StringComparison.OrdinalIgnoreCase));
        if (!isVlcRunning)
        {
            suggestions.Add(new SuggestedAppModel("VLC Media Player", SymbolRegular.Video24, "vlc:"));
        }

        // 3. YouTube Music
        bool isYtRunning = Applications.Any(a => 
            a.Title.Contains("YouTube Music", StringComparison.OrdinalIgnoreCase) || 
            a.ApplicationName.Contains("YouTube Music", StringComparison.OrdinalIgnoreCase));
        if (!isYtRunning)
        {
            suggestions.Add(new SuggestedAppModel("YouTube Music", SymbolRegular.Globe24, "https://music.youtube.com"));
        }

        // 4. Windows Media Player
        bool isWmpRunning = Applications.Any(a => 
            a.ApplicationName.Contains("Media Player", StringComparison.OrdinalIgnoreCase) || 
            a.ApplicationName.Contains("Reproductor", StringComparison.OrdinalIgnoreCase) ||
            a.ApplicationName.Contains("ZuneMusic", StringComparison.OrdinalIgnoreCase) ||
            a.SessionId.Contains("wmplayer", StringComparison.OrdinalIgnoreCase) ||
            a.SessionId.Contains("ZuneMusic", StringComparison.OrdinalIgnoreCase));
        if (!isWmpRunning)
        {
            suggestions.Add(new SuggestedAppModel("Windows Media Player", SymbolRegular.Play24, "microsoft-media-player:"));
        }

        if (SuggestedApps.Select(app => app.ActionUrl).SequenceEqual(suggestions.Select(app => app.ActionUrl)))
            return;

        SuggestedApps.Clear();
        foreach (SuggestedAppModel suggestion in suggestions)
            SuggestedApps.Add(suggestion);
    }

    public void Dispose()
    {
        Deactivate();
    }
}
