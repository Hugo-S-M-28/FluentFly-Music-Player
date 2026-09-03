using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Contracts;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

public partial class EditTrackWindowViewModel : ObservableObject, IDisposable
{
    #region Track Editor Dependencies, State & Initialization Lifecycle

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private readonly TrackModel _track;
    private readonly IPlaybackService _playbackService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IDialogService _dialogService;
    private readonly ISystemShellService _systemShellService;
    private readonly ILibraryService _libraryService;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly ILyricsContentService _lyricsContentService;
    private readonly IMediaArtworkService _artworkService;
    private CancellationTokenSource? _artworkCts;
    private readonly ITrackAudioAnalysisService _trackAudioAnalysisService;

    [ObservableProperty]
    private string title = string.Empty;

    [ObservableProperty]
    private string artist = string.Empty;

    [ObservableProperty]
    private string collaborators = string.Empty;

    [ObservableProperty]
    private string album = string.Empty;

    [ObservableProperty]
    private string genre = string.Empty;

    [ObservableProperty]
    private string trackNumber = string.Empty;

    [ObservableProperty]
    private string lyrics = string.Empty;

    [ObservableProperty]
    private string headerTitle = string.Empty;

    [ObservableProperty]
    private string headerArtist = string.Empty;

    [ObservableProperty]
    private string headerFileInfo = string.Empty;

    [ObservableProperty]
    private string headerDuration = string.Empty;

    [ObservableProperty]
    private ImageSource? albumArtImage;

    [ObservableProperty]
    private bool hasAlbumArt;

    [ObservableProperty]
    private bool isPlaying;

    [ObservableProperty]
    private bool isAutoSyncEnabled = true;

    private string? _newAlbumArtPath;

    /// <summary>
    /// Lets the View refresh its visual layout after a theme or accent update,
    /// without coupling the View to the application messenger.
    /// </summary>
    public event EventHandler? VisualRefreshRequested;
    public event EventHandler? CloseRequested;

    public EditTrackWindowModel WindowModel { get; }

    #endregion

    #region Track Metadata Properties & Observable State

    public EditTrackWindowViewModel(
        TrackModel track,
        IPlaybackService playbackService,
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        ISystemShellService systemShellService,
        ILibraryService libraryService,
        IMessenger messenger,
        IUiDispatcher uiDispatcher,
        ILyricsContentService lyricsContentService,
        IMediaArtworkService artworkService,
        ITrackAudioAnalysisService trackAudioAnalysisService,
        EditTrackWindowModel windowModel)
    {
        _track = track;
        _playbackService = playbackService;
        _fileDialogService = fileDialogService;
        _dialogService = dialogService;
        _systemShellService = systemShellService;
        _libraryService = libraryService;
        _messenger = messenger;
        _uiDispatcher = uiDispatcher;
        _lyricsContentService = lyricsContentService;
        _artworkService = artworkService;
        _trackAudioAnalysisService = trackAudioAnalysisService;
        WindowModel = windowModel;

        Title = track.Title ?? string.Empty;
        Artist = track.Artist ?? string.Empty;
        Collaborators = track.Collaborators ?? string.Empty;
        Album = track.Album ?? string.Empty;
        Genre = track.Genre ?? string.Empty;
        TrackNumber = track.TrackNumber > 0 ? track.TrackNumber.ToString() : string.Empty;

        HeaderTitle = EditTrackWindowModel.FormatHeaderTitle(Title, LocalizationManager.GetString("Edit_Untitled"));
        HeaderArtist = EditTrackWindowModel.FormatHeaderArtist(Artist, Collaborators, LocalizationManager.GetString("Edit_UnknownArtist"));
        HeaderFileInfo = Path.GetFileName(track.FilePath) ?? string.Empty;
        HeaderDuration = track.Duration.ToString(@"m\:ss");

        LoadLyrics();
        LoadAlbumArt(track.AlbumArtPath);

        _playbackService.PropertyChanged += PlayerService_PropertyChanged;
        _messenger.Register<ThemeChangedMessage>(this, static (recipient, _) =>
            ((EditTrackWindowViewModel)recipient).RequestVisualRefresh());
        _messenger.Register<UpdateAccentColorMessage>(this, static (recipient, _) =>
            ((EditTrackWindowViewModel)recipient).RequestVisualRefresh());
        UpdatePlayPauseState();
    }

    private void RequestVisualRefresh()
    {
        _ = _uiDispatcher.InvokeAsync(() =>
            VisualRefreshRequested?.Invoke(this, EventArgs.Empty));
    }

    private void PlayerService_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MusicPlayerService.IsPlaying) || e.PropertyName == nameof(MusicPlayerService.CurrentTrack))
        {
            UpdatePlayPauseState();
        }
    }

    private void UpdatePlayPauseState()
    {
        IsPlaying = _playbackService.CurrentTrack?.FilePath == _track.FilePath &&
            _playbackService.IsPlaying;
    }

    #endregion

    #region Album Artwork Management (Picker, Clipboard, Persistence)

    private void LoadLyrics()
    {
        try
        {
            Lyrics = _lyricsContentService.LoadText(_track);
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to load lyrics");
        }
    }

    private void LoadAlbumArt(string? artPath)
    {
        CancellationTokenSource current = new();
        CancellationTokenSource? previous = Interlocked.Exchange(ref _artworkCts, current);
        previous?.Cancel();
        previous?.Dispose();
        _ = LoadAlbumArtAsync(artPath, current);
    }

    private async Task LoadAlbumArtAsync(string? artPath, CancellationTokenSource cancellation)
    {
        try
        {
            MediaArtworkResult result = await _artworkService.LoadPathAsync(
                artPath,
                MediaArtworkSize.AlbumCard,
                cancellation.Token).ConfigureAwait(true);
            if (!cancellation.IsCancellationRequested && ReferenceEquals(_artworkCts, cancellation))
            {
                AlbumArtImage = result.Image;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to load album art image");
            AlbumArtImage = null;
        }
        finally
        {
            if (ReferenceEquals(Interlocked.CompareExchange(ref _artworkCts, null, cancellation), cancellation))
            {
                cancellation.Dispose();
            }
        }
    }

    #endregion

    #region Real-Time Lyrics Synchronizer & Timestamp Insertion

    partial void OnTitleChanged(string value)
    {
        HeaderTitle = EditTrackWindowModel.FormatHeaderTitle(value, LocalizationManager.GetString("Edit_Untitled"));
    }

    partial void OnArtistChanged(string value)
    {
        HeaderArtist = EditTrackWindowModel.FormatHeaderArtist(value, Collaborators, LocalizationManager.GetString("Edit_UnknownArtist"));
    }

    partial void OnCollaboratorsChanged(string value)
    {
        HeaderArtist = EditTrackWindowModel.FormatHeaderArtist(Artist, value, LocalizationManager.GetString("Edit_UnknownArtist"));
    }

    partial void OnAlbumArtImageChanged(ImageSource? value)
    {
        HasAlbumArt = value != null;
    }

    #endregion

    #region Tag Persistence, Audio Preview & File Operations

    [RelayCommand]
    public void SelectAlbumArt()
    {
        var filePath = _fileDialogService.OpenFile(
            LocalizationManager.GetString("Edit_SelectArtTitle"),
            LocalizationManager.GetString("Edit_ArtFilter")
        );

        if (!string.IsNullOrEmpty(filePath))
        {
            _newAlbumArtPath = filePath;
            LoadAlbumArt(filePath);
        }
    }

    [RelayCommand]
    public async Task CopyAlbumArtAsync()
    {
        try
        {
            BitmapSource? bitmapToCopy = GetFullResolutionArtworkBitmap() ?? (AlbumArtImage as BitmapSource);
            if (bitmapToCopy == null)
            {
                await _dialogService.ShowErrorAsync(
                    LocalizationManager.GetString("Edit_ErrorTitle"),
                    LocalizationManager.GetString("Edit_NoArtError")
                );
                return;
            }

            bool copied = await SetClipboardImageWithRetryAsync(bitmapToCopy);
            if (copied)
            {
                await _dialogService.ShowMessageAsync(
                    LocalizationManager.GetString("Edit_CopyArt"),
                    LocalizationManager.GetString("Edit_CopyArtSuccess")
                );
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to copy album art to clipboard");
            await _dialogService.ShowErrorAsync(
                LocalizationManager.GetString("Edit_ErrorTitle"),
                string.Format(LocalizationManager.GetString("General_UnexpectedError"), ex.Message)
            );
        }
    }

    [RelayCommand]
    public async Task SaveAlbumArtAsync()
    {
        try
        {
            BitmapSource? bitmapToSave = GetFullResolutionArtworkBitmap() ?? (AlbumArtImage as BitmapSource);
            string? currentArtPath = _newAlbumArtPath ?? _track.AlbumArtPath;

            bool hasValidPath = !string.IsNullOrEmpty(currentArtPath) && new FileInfo(currentArtPath).Exists;
            if (bitmapToSave == null && !hasValidPath)
            {
                await _dialogService.ShowErrorAsync(
                    LocalizationManager.GetString("Edit_ErrorTitle"),
                    LocalizationManager.GetString("Edit_NoArtError")
                );
                return;
            }

            string suggestedName = GenerateSuggestedCoverFileName();
            string? targetPath = _fileDialogService.SaveFile(
                LocalizationManager.GetString("Edit_SaveArtTitle"),
                LocalizationManager.GetString("Edit_SaveArtFilter"),
                suggestedName
            );

            if (string.IsNullOrWhiteSpace(targetPath)) return;

            string ext = Path.GetExtension(targetPath).ToLowerInvariant();

            // If source file exists and target format matches extension, copy directly for lossless 1:1 save
            if (hasValidPath && string.Equals(Path.GetExtension(currentArtPath!), ext, StringComparison.OrdinalIgnoreCase))
            {
                await Task.Run(() => new FileInfo(currentArtPath!).CopyTo(targetPath, overwrite: true));
            }
            else if (bitmapToSave != null)
            {
                await Task.Run(() =>
                {
                    BitmapEncoder encoder = ext switch
                    {
                        ".jpg" or ".jpeg" => new JpegBitmapEncoder { QualityLevel = 95 },
                        _ => new PngBitmapEncoder()
                    };
                    encoder.Frames.Add(BitmapFrame.Create(bitmapToSave));

                    using var stream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None);
                    encoder.Save(stream);
                });
            }

            await _dialogService.ShowMessageAsync(
                LocalizationManager.GetString("Edit_SaveArtTitle"),
                LocalizationManager.GetString("Edit_SaveArtSuccess")
            );
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to save album art to file");
            await _dialogService.ShowErrorAsync(
                LocalizationManager.GetString("Edit_ErrorTitle"),
                LocalizationManager.GetString("Edit_SaveArtError")
            );
        }
    }

    private BitmapSource? GetFullResolutionArtworkBitmap()
    {
        string? path = _newAlbumArtPath ?? _track.AlbumArtPath;
        if (!string.IsNullOrEmpty(path) && new FileInfo(path).Exists)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Failed to load full resolution album art from path {Path}", path);
            }
        }
        return AlbumArtImage as BitmapSource;
    }

    private string GenerateSuggestedCoverFileName()
    {
        string name;
        if (!string.IsNullOrWhiteSpace(Artist) && !string.IsNullOrWhiteSpace(Title))
        {
            name = $"{Artist} - {Title} - Cover.png";
        }
        else if (!string.IsNullOrWhiteSpace(Album))
        {
            name = $"{Album} - Cover.png";
        }
        else if (!string.IsNullOrWhiteSpace(Title))
        {
            name = $"{Title} - Cover.png";
        }
        else
        {
            name = "Cover.png";
        }

        foreach (char c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name;
    }

    private async Task<bool> SetClipboardImageWithRetryAsync(BitmapSource bitmap)
    {
        bool success = false;
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await _uiDispatcher.InvokeAsync(() =>
                {
                    Clipboard.SetImage(bitmap);
                    success = true;
                });
                if (success) return true;
            }
            catch (Exception ex) when (attempt < 3)
            {
                Logger.Warn(ex, "Clipboard.SetImage attempt {Attempt} failed, retrying...", attempt);
                await Task.Delay(100);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Clipboard.SetImage failed on final attempt");
            }
        }
        return success;
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        try
        {
            int num = 0;
            if (!string.IsNullOrWhiteSpace(TrackNumber))
            {
                int.TryParse(TrackNumber, out num);
            }

            var success = await _libraryService.UpdateTrackMetadataAsync(
                _track,
                Title,
                Artist,
                Collaborators,
                Album,
                Genre,
                num,
                _newAlbumArtPath
            );

            if (success)
            {
                await _libraryService.UpdateTrackLyricsAsync(_track, Lyrics);
                await Task.Delay(100);
                CloseRequested?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                await _dialogService.ShowErrorAsync(
                    LocalizationManager.GetString("Edit_ErrorTitle"),
                    LocalizationManager.GetString("Edit_SaveErrorMsg")
                );
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Crash during track save");
            await _dialogService.ShowErrorAsync(
                LocalizationManager.GetString("Edit_ErrorTitle"),
                string.Format(LocalizationManager.GetString("General_UnexpectedError"), ex.Message)
            );
        }
    }

    [RelayCommand]
    public void Cancel()
    {
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public void PlayPause()
    {
        if (_playbackService.CurrentTrack?.FilePath != _track.FilePath)
        {
            _playbackService.PlayQueue([_track], 0);
        }
        else
        {
            _playbackService.TogglePlayPause();
        }
    }

    public int InsertTimestamp(int selectionStart, int selectionLength)
    {
        try
        {
            if (_playbackService.CurrentTrack?.FilePath != _track.FilePath)
            {
                _playbackService.PlayQueue([_track], 0);
            }

            LyricsInsertionResult result = EditTrackWindowModel.InsertTimestamp(
                Lyrics,
                selectionStart,
                selectionLength,
                _playbackService.CurrentPosition);
            Lyrics = result.Lyrics;
            return result.CaretIndex;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to sync lyrics with current time");
            return Math.Clamp(selectionStart, 0, Lyrics.Length);
        }
    }

    [RelayCommand]
    public void LoadLrc()
    {
        var filePath = _fileDialogService.OpenFile(
            LocalizationManager.GetString("Edit_SelectLrcTitle"),
            LocalizationManager.GetString("Edit_LrcFilter")
        );

        if (!string.IsNullOrEmpty(filePath))
        {
            try
            {
                Lyrics = _lyricsContentService.LoadTextFile(filePath);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to load LRC file");
                _ = _dialogService.ShowErrorAsync(
                    LocalizationManager.GetString("Edit_ErrorTitle"),
                    LocalizationManager.GetString("Edit_LrcLoadError")
                );
            }
        }
    }

    [RelayCommand]
    public async Task AutoSyncAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(Lyrics)) return;

            if (!EditTrackWindowModel.ContainsTimestamp(Lyrics))
            {
                await _dialogService.ShowMessageAsync(
                    LocalizationManager.GetString("Edit_AutoSyncNoTimestampsTitle"),
                    LocalizationManager.GetString("Edit_AutoSyncNoTimestampsMsg")
                );
                return;
            }

            IsAutoSyncEnabled = false;

            double audioPeakMs = await _trackAudioAnalysisService
                .DetectFirstVocalOnsetAsync(_track.FilePath);

            if (audioPeakMs < 0)
            {
                await _dialogService.ShowErrorAsync(
                    LocalizationManager.GetString("Edit_ErrorTitle"),
                    LocalizationManager.GetString("Edit_AutoSyncAnalysisError")
                );
                return;
            }

            if (!WindowModel.TrySynchronizeLyrics(
                    Lyrics,
                    audioPeakMs,
                    out string synchronizedLyrics,
                    out double offsetMs))
            {
                return;
            }

            Lyrics = synchronizedLyrics;

            await _dialogService.ShowMessageAsync(
                LocalizationManager.GetString("Edit_AutoSyncSuccessTitle"),
                string.Format(LocalizationManager.GetString("Edit_AutoSyncSuccessMsg"), offsetMs / 1000.0)
            );
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Auto-sync failed");
        }
        finally
        {
            IsAutoSyncEnabled = true;
        }
    }

    [RelayCommand]
    public void ShiftLyrics(string amountStr)
    {
        if (double.TryParse(amountStr, out double amount))
        {
            Lyrics = WindowModel.ShiftTimestamps(Lyrics, amount);
        }
    }

    [RelayCommand]
    public void OpenLocation()
    {
        _systemShellService.RevealInFileExplorer(_track.FilePath);
    }

    #endregion

    #region Resource Cleanup & Disposal

    public void Cleanup()
    {
        Dispose();
    }

    public void Dispose()
    {
        CancellationTokenSource? artworkCts = Interlocked.Exchange(ref _artworkCts, null);
        artworkCts?.Cancel();
        artworkCts?.Dispose();
        _playbackService.PropertyChanged -= PlayerService_PropertyChanged;
        _messenger.Unregister<ThemeChangedMessage>(this);
        _messenger.Unregister<UpdateAccentColorMessage>(this);
        GC.SuppressFinalize(this);
    }

    #endregion
}
