using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.Services;

public class LibraryService : ILibraryService, IDisposable
{
    #region Service Dependencies, Internal State & Initialization Lifecycle

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly ISettingsService _settingsService;
    private readonly Lazy<IPlaybackService> _playbackService;
    private readonly IMediaArtworkService _artworkService;
    private readonly List<FileSystemWatcher> _watchers = new();
    private bool _isScanning;
    private readonly SemaphoreSlim _scanSemaphore = new(1, 1);
    private CancellationTokenSource? _debounceCts;
    private CancellationTokenSource? _derivedRefreshCts;
    private CancellationTokenSource? _saveLibraryCts;
    private readonly object _watcherLock = new();
    private readonly Dictionary<string, TrackModel> _trackIndex = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<PendingLibraryChange> _pendingChanges = new();
    private readonly object _pendingChangesLock = new();

    private readonly HashSet<string> _supportedExtensionsSet = new(
        AudioReaderFactory.GetSupportedExtensions().Select(ext => ext.ToLowerInvariant()),
        StringComparer.OrdinalIgnoreCase
    );

    private static string ArtCachePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FluentFlyout", "ArtCache");

    private static string LibraryFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FluentFlyout",
        "library.json"
    );

    private sealed record FileEntry(string FullPath, long LastWriteTimeUtcTicks);

    private enum PendingLibraryChangeKind
    {
        Upsert,
        Remove,
        Rename
    }

    private sealed record PendingLibraryChange(PendingLibraryChangeKind Kind, string Path, string? OldPath = null);

    public LibraryService(
        ISettingsService settingsService,
        Lazy<IPlaybackService> playbackService,
        IMediaArtworkService artworkService)
    {
        _settingsService = settingsService;
        _playbackService = playbackService;
        _artworkService = artworkService;
    }

    #endregion

    #region Observable Library Collections & Metadata Events

    public BulkObservableCollection<TrackModel> Tracks { get; } = new();
    public BulkObservableCollection<LibraryAlbum> Albums { get; } = new();
    public BulkObservableCollection<LibraryArtist> Artists { get; } = new();

    IReadOnlyList<TrackModel> ILibraryService.Tracks => Tracks;
    IReadOnlyList<LibraryAlbum> ILibraryService.Albums => Albums;
    IReadOnlyList<LibraryArtist> ILibraryService.Artists => Artists;

    public event EventHandler<TrackModel>? TrackMetadataUpdated;
    public event EventHandler<TrackModel>? TrackLyricsUpdated;
    public event EventHandler<TrackModel>? TrackPlayCountUpdated;

    #endregion

    #region Asynchronous File System Scanner & Library Indexing

    public async Task InitializeAsync()
    {
        if (!Directory.Exists(ArtCachePath)) Directory.CreateDirectory(ArtCachePath);

        // Load existing library from JSON first (very fast)
        await LoadLibraryAsync();
        await RefreshDerivedCollectionsAsync(); // Initial build from cache on background thread

        SetupWatchers();

        // Start disk scan in background without awaiting it to unblock UI
        _ = Task.Run(async () =>
        {
            await ScanLibraryAsync();
        });
    }

    public async Task ScanLibraryAsync()
    {
        if (_isScanning) return;

        if (!await _scanSemaphore.WaitAsync(0))
        {
            // Already scanning, skip this request
            return;
        }

        _isScanning = true;
        try
        {
            var folders = _settingsService.Current.MusicLibraryFolders;
            if (folders == null || folders.Count == 0)
            {
                return;
            }

            var hiddenFolders = _settingsService.Current.HiddenMusicLibraryFolders;
            var folderList = (hiddenFolders != null && hiddenFolders.Count > 0)
                ? folders.Where(f => !hiddenFolders.Contains(f, StringComparer.OrdinalIgnoreCase)).ToList()
                : folders.ToList();
            var tracksToUpsert = new List<TrackModel>();
            var normalizedExclusions = GetNormalizedExclusions();

            // Enumerate files safely on a background thread first
            var filesToProcess = new List<FileEntry>();
            await Task.Run(() =>
            {
                foreach (var folder in folderList)
                {
                    if (EnvironmentPathResolver.TryResolve(folder, out string resolvedFolder) &&
                        Directory.Exists(resolvedFolder))
                    {
                        filesToProcess.AddRange(SafeEnumerateFiles(resolvedFolder, normalizedExclusions));
                    }
                }
            });

            // Convert to hash set without lock contention in parallel loop
            var filesInLibrary = filesToProcess.Select(e => e.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Process metadata extraction in parallel
            await Task.Run(() =>
            {
                Parallel.ForEach(filesToProcess, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, entry =>
                {
                    if (NeedsMetadataRefresh(entry.FullPath, entry.LastWriteTimeUtcTicks))
                    {
                        var track = ExtractMetadata(entry.FullPath);
                        if (track != null)
                        {
                            lock (tracksToUpsert)
                            {
                                tracksToUpsert.Add(track);
                            }
                        }
                    }
                });
            });

            var indexedPaths = _trackIndex.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var tracksToRemove = indexedPaths.Except(filesInLibrary, StringComparer.OrdinalIgnoreCase).ToList();

            await ApplyTrackChangesAsync(tracksToUpsert, tracksToRemove);
        }
        finally
        {
            _isScanning = false;
            _scanSemaphore.Release();
            _ = MemoryManagementService.OptimizeMemoryAsync();
        }
    }

    private IEnumerable<FileEntry> SafeEnumerateFiles(string path, List<string> normalizedExclusions)
    {
        var files = new List<FileEntry>();
        try
        {
            var dirInfo = new DirectoryInfo(path);
            if (dirInfo.Exists && !IsPathExcluded(dirInfo.FullName, normalizedExclusions))
            {
                SafeEnumerateFilesInternal(dirInfo, files, normalizedExclusions);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, $"Failed to initialize file enumeration for: {path}");
        }
        return files;
    }

    private void SafeEnumerateFilesInternal(DirectoryInfo dirInfo, List<FileEntry> result, List<string> normalizedExclusions)
    {
        try
        {
            foreach (var file in dirInfo.EnumerateFiles())
            {
                var ext = file.Extension;
                if (!string.IsNullOrEmpty(ext) && _supportedExtensionsSet.Contains(ext) && !IsPathExcluded(file.FullName, normalizedExclusions))
                {
                    result.Add(new FileEntry(file.FullName, file.LastWriteTimeUtc.Ticks));
                }
            }

            foreach (var subDir in dirInfo.EnumerateDirectories())
            {
                if (!IsPathExcluded(subDir.FullName, normalizedExclusions))
                {
                    SafeEnumerateFilesInternal(subDir, result, normalizedExclusions);
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            // Ignore folders without permissions
        }
        catch (DirectoryNotFoundException)
        {
            // Ignore directories deleted mid-scan
        }
        catch (PathTooLongException)
        {
            // Ignore extremely long paths
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, $"Error traversing directory: {dirInfo.FullName}");
        }
    }

    #endregion

    #region File System Watchers, Debounced Queue & Real-Time Sync

    private void SetupWatchers()
    {
        foreach (var watcher in _watchers)
        {
            watcher.Dispose();
        }
        _watchers.Clear();

        var folders = _settingsService.Current.MusicLibraryFolders;
        if (folders == null) return;

        var hiddenFolders = _settingsService.Current.HiddenMusicLibraryFolders;
        var activeFolders = (hiddenFolders != null && hiddenFolders.Count > 0)
            ? folders.Where(f => !hiddenFolders.Contains(f, StringComparer.OrdinalIgnoreCase))
            : folders;

        foreach (var folder in activeFolders)
        {
            if (!EnvironmentPathResolver.TryResolve(folder, out string resolvedFolder) ||
                !Directory.Exists(resolvedFolder))
            {
                continue;
            }

            try
            {
                var watcher = new FileSystemWatcher(resolvedFolder)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime,
                    EnableRaisingEvents = true
                };

                watcher.Created += OnFileChanged;
                watcher.Changed += OnFileChanged;
                watcher.Deleted += OnFileChanged;
                watcher.Renamed += OnFileChanged;

                _watchers.Add(watcher);
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, $"Failed to setup watcher for {folder}");
            }
        }
    }

    private void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        if (e is RenamedEventArgs renamedEventArgs)
        {
            QueueLibraryChange(new PendingLibraryChange(PendingLibraryChangeKind.Rename, renamedEventArgs.FullPath, renamedEventArgs.OldFullPath));
            return;
        }

        var kind = e.ChangeType == WatcherChangeTypes.Deleted
            ? PendingLibraryChangeKind.Remove
            : PendingLibraryChangeKind.Upsert;

        QueueLibraryChange(new PendingLibraryChange(kind, e.FullPath));
    }

    private void QueueLibraryChange(PendingLibraryChange change)
    {
        lock (_watcherLock)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = new CancellationTokenSource();
            var token = _debounceCts.Token;
            lock (_pendingChangesLock)
            {
                _pendingChanges.Add(change);
            }

            _ = DebouncePendingChangesAsync(token);
        }
    }

    private async Task DebouncePendingChangesAsync(CancellationToken token)
    {
        try
        {
            if (!await WaitForDebounceAsync(TimeSpan.FromSeconds(2), token).ConfigureAwait(false))
            {
                return;
            }

            await ProcessPendingChangesAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Error processing pending library changes");
        }
    }

    internal static async Task<bool> WaitForDebounceAsync(
        TimeSpan delay,
        CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            return false;
        }

        Task delayTask = Task.Delay(delay);
        var cancellationSignal = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration registration = token.Register(
            static state => ((TaskCompletionSource<bool>)state!).TrySetResult(true),
            cancellationSignal);

        Task completedTask = await Task.WhenAny(
            delayTask,
            cancellationSignal.Task).ConfigureAwait(false);
        return ReferenceEquals(completedTask, delayTask) && !token.IsCancellationRequested;
    }

    private async Task ProcessPendingChangesAsync()
    {
        List<PendingLibraryChange> pendingChanges;
        lock (_pendingChangesLock)
        {
            pendingChanges = [.. _pendingChanges];
            _pendingChanges.Clear();
        }

        if (pendingChanges.Count == 0)
            return;

        var removePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var upsertPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var change in pendingChanges)
        {
            switch (change.Kind)
            {
                case PendingLibraryChangeKind.Remove:
                    removePaths.Add(change.Path);
                    upsertPaths.Remove(change.Path);
                    break;
                case PendingLibraryChangeKind.Rename:
                    if (!string.IsNullOrWhiteSpace(change.OldPath))
                    {
                        removePaths.Add(change.OldPath);
                        upsertPaths.Remove(change.OldPath);
                    }
                    if (IsSupportedLibraryFile(change.Path))
                    {
                        upsertPaths.Add(change.Path);
                    }
                    break;
                default:
                    if (IsSupportedLibraryFile(change.Path))
                    {
                        upsertPaths.Add(change.Path);
                        removePaths.Remove(change.Path);
                    }
                    break;
            }
        }

        var tracksToUpsert = await Task.Run(() =>
        {
            var updatedTracks = new List<TrackModel>();
            foreach (var path in upsertPaths)
            {
                if (!File.Exists(path) || IsPathExcluded(path) || !IsInMonitoredFolders(path))
                    continue;

                if (!NeedsMetadataRefresh(path))
                    continue;

                var extracted = ExtractMetadata(path);
                if (extracted != null)
                {
                    updatedTracks.Add(extracted);
                }
            }

            return updatedTracks;
        });

        await ApplyTrackChangesAsync(tracksToUpsert, removePaths);
    }

    private async Task ApplyTrackChangesAsync(IReadOnlyList<TrackModel> tracksToUpsert, IEnumerable<string> trackPathsToRemove)
    {
        var removeSet = trackPathsToRemove.ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool hasChanges = removeSet.Count > 0 || tracksToUpsert.Count > 0;
        if (!hasChanges)
            return;

        await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
        {
            if (removeSet.Count > 0)
            {
                var remainingTracks = Tracks.Where(t => !removeSet.Contains(t.FilePath)).ToList();
                Tracks.ReplaceAll(remainingTracks);
            }

            var tracksToAdd = new List<TrackModel>();
            foreach (var updatedTrack in tracksToUpsert)
            {
                if (_trackIndex.TryGetValue(updatedTrack.FilePath, out var existingTrack))
                {
                    UpdateTrack(existingTrack, updatedTrack);
                }
                else
                {
                    tracksToAdd.Add(updatedTrack);
                }
            }

            if (tracksToAdd.Count > 0)
            {
                Tracks.AddRange(tracksToAdd);
            }

            RebuildTrackIndex();
        });

        ScheduleLibrarySave();
        ScheduleDerivedCollectionsRefresh();
    }

    private void UpdateTrack(TrackModel target, TrackModel source)
    {
        target.Title = source.Title;
        target.Artist = source.Artist;
        target.Collaborators = source.Collaborators;
        target.Album = source.Album;
        target.Duration = source.Duration;
        target.TrackNumber = source.TrackNumber;
        target.Genre = source.Genre;
        target.HasLyrics = source.HasLyrics;
        target.AlbumArtPath = source.AlbumArtPath;
        target.FileModifiedUtcTicks = source.FileModifiedUtcTicks;
        target.RefreshSearchIndex();
        TrackMetadataUpdated?.Invoke(this, target);
    }

    #endregion

    #region Audio Tag Extraction, TagLib Metadata & File Mutation

    public TrackModel ExtractMetadata(string filePath)
    {
        try
        {
            using var file = TagLib.File.Create(filePath);
            var duration = file.Properties?.Duration ?? TimeSpan.Zero;
            var title = file.Tag?.Title ?? Path.GetFileNameWithoutExtension(filePath);
            var performers = file.Tag?.Performers ?? Array.Empty<string>();
            string artist;
            string collaborators;

            if (performers.Length > 1)
            {
                artist = performers[0].Trim();
                collaborators = string.Join("; ", performers.Skip(1).Select(p => p.Trim()).Where(p => !string.IsNullOrEmpty(p)));
            }
            else if (performers.Length == 1 && performers[0].Contains(';'))
            {
                var split = performers[0].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                artist = split.Length > 0 ? split[0] : (file.Tag?.FirstAlbumArtist ?? "Unknown Artist");
                collaborators = split.Length > 1 ? string.Join("; ", split.Skip(1)) : string.Empty;
            }
            else
            {
                artist = performers.Length > 0 ? performers[0].Trim() : (file.Tag?.FirstAlbumArtist ?? "Unknown Artist");
                collaborators = string.Empty;
            }

            var album = file.Tag?.Album ?? "Unknown Album";
            var trackNumber = (int)(file.Tag?.Track ?? 0);
            var year = (int)(file.Tag?.Year ?? 0);
            var genre = file.Tag?.FirstGenre ?? string.Empty;

            var track = new TrackModel
            {
                FilePath = filePath,
                Title = title,
                Artist = artist,
                Collaborators = collaborators,
                Album = album,
                Duration = duration,
                TrackNumber = trackNumber,
                Genre = genre,
                HasLyrics = !string.IsNullOrWhiteSpace(file.Tag?.Lyrics),
                FileModifiedUtcTicks = File.GetLastWriteTimeUtc(filePath).Ticks
            };
            track.RefreshSearchIndex();

            // Check for lyrics file (.lrc)
            var lrcPath = Path.ChangeExtension(filePath, ".lrc");
            if (File.Exists(lrcPath))
            {
                track.HasLyrics = true;
            }

            // Store album art to disk cache
            if (file.Tag?.Pictures != null && file.Tag.Pictures.Length > 0)
            {
                var picture = file.Tag.Pictures[0];
                if (picture?.Data?.Data != null)
                {
                    string hash = GetHash(picture.Data.Data);
                    string cacheFile = Path.Combine(ArtCachePath, hash + ".jpg");

                    if (!File.Exists(cacheFile))
                    {
                        try
                        {
                            File.WriteAllBytes(cacheFile, picture.Data.Data);
                        }
                        catch (IOException)
                        {
                            // In case another thread is writing/wrote the file
                        }
                    }

                    track.AlbumArtPath = cacheFile;
                }
            }

            return track;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to read metadata for {filePath}");
            var fallbackTrack = new TrackModel
            {
                FilePath = filePath,
                Title = Path.GetFileNameWithoutExtension(filePath),
                Artist = "Unknown Artist",
                Album = "Unknown Album"
            };
            fallbackTrack.RefreshSearchIndex();
            return fallbackTrack;
        }
    }

    public async Task<bool> UpdateTrackMetadataAsync(TrackModel track, string newTitle, string newArtist, string newCollaborators, string newAlbum, string newGenre, int newTrackNumber = 0, string? newAlbumArtPath = null)
    {
        bool wasPlaying = false;
        TimeSpan lastPosition = TimeSpan.Zero;

        try
        {
            // Release file lock if it's being played
            if (_playbackService.Value.CurrentTrack?.FilePath == track.FilePath)
            {
                wasPlaying = _playbackService.Value.IsPlaying;
                lastPosition = _playbackService.Value.CurrentPosition;
                _playbackService.Value.Stop();
                await WaitForFileAvailabilityAsync(track.FilePath);
            }

            byte[]? selectedArtworkBytes = null;
            string? selectedArtworkMimeType = null;
            if (!string.IsNullOrEmpty(newAlbumArtPath) && File.Exists(newAlbumArtPath))
            {
                selectedArtworkBytes = await File.ReadAllBytesAsync(newAlbumArtPath).ConfigureAwait(false);
                selectedArtworkMimeType = Path.GetExtension(newAlbumArtPath).ToLowerInvariant() switch
                {
                    ".png" => "image/png",
                    ".bmp" => "image/bmp",
                    ".webp" => "image/webp",
                    _ => "image/jpeg"
                };
            }

            await SaveTagFileWithRetryAsync(track.FilePath, file =>
            {
                file.Tag.Title = newTitle;

                // Merge main artist and collaborators for the Performers tag
                var performersList = new List<string> { newArtist };
                if (!string.IsNullOrWhiteSpace(newCollaborators))
                {
                    var extraArtists = newCollaborators.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                                                       .Select(a => a.Trim())
                                                       .Where(a => !string.IsNullOrEmpty(a));
                    performersList.AddRange(extraArtists);
                }
                file.Tag.Performers = performersList.ToArray();

                file.Tag.Album = newAlbum;
                file.Tag.AlbumArtists = new[] { newArtist };
                file.Tag.Genres = new[] { newGenre };
                file.Tag.Track = (uint)Math.Max(0, newTrackNumber);

                // Update album art if a new image was selected
                if (selectedArtworkBytes is not null)
                {
                    file.Tag.Pictures = new TagLib.IPicture[]
                    {
                        new TagLib.Picture(new TagLib.ByteVector(selectedArtworkBytes))
                        {
                            Type = TagLib.PictureType.FrontCover,
                            MimeType = selectedArtworkMimeType,
                            Description = "Cover"
                        }
                    };
                }
            });

            // Update model in memory
            track.Title = newTitle;
            track.Artist = newArtist;
            track.Collaborators = newCollaborators;
            track.Album = newAlbum;
            track.Genre = newGenre;
            track.TrackNumber = newTrackNumber;
            track.FileModifiedUtcTicks = File.GetLastWriteTimeUtc(track.FilePath).Ticks;
            track.RefreshSearchIndex();

            // Update album art cache if changed
            if (selectedArtworkBytes is not null)
            {
                string? oldAlbumArtPath = track.AlbumArtPath;
                string hash = GetHash(selectedArtworkBytes);
                string cacheFile = Path.Combine(ArtCachePath, hash + ".jpg");

                if (!File.Exists(cacheFile))
                {
                    await File.WriteAllBytesAsync(cacheFile, selectedArtworkBytes).ConfigureAwait(false);
                }

                track.AlbumArtPath = cacheFile;

                // Invalidate only affected cached images instead of clearing the full image cache.
                if (!string.IsNullOrWhiteSpace(oldAlbumArtPath))
                {
                    _artworkService.Invalidate(oldAlbumArtPath);
                }
                _artworkService.Invalidate(cacheFile);
            }

            // Re-save library and notify UI
            ScheduleLibrarySave();
            ScheduleDerivedCollectionsRefresh();
            TrackMetadataUpdated?.Invoke(this, track);

            // Resume playback if it was playing (optional, but nice)
            if (wasPlaying)
            {
                _playbackService.Value.Play(track);
                _playbackService.Value.Seek(lastPosition);
            }

            return true;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to update metadata for {track.FilePath}");
            return false;
        }
    }

    public async Task<bool> UpdateTrackLyricsAsync(TrackModel track, string lyricsText)
    {
        bool wasPlaying = false;
        TimeSpan lastPosition = TimeSpan.Zero;

        try
        {
            // Release file lock if it's being played
            if (_playbackService.Value.CurrentTrack?.FilePath == track.FilePath)
            {
                wasPlaying = _playbackService.Value.IsPlaying;
                lastPosition = _playbackService.Value.CurrentPosition;
                _playbackService.Value.Stop();
                await WaitForFileAvailabilityAsync(track.FilePath);
            }

            // 1. Save to internal tags
            await SaveTagFileWithRetryAsync(track.FilePath, file =>
            {
                file.Tag.Lyrics = lyricsText;
            });

            // 2. Save to external .lrc if it contains timestamps
            if (lyricsText.Contains("[") && lyricsText.Contains("]"))
            {
                var lrcPath = Path.ChangeExtension(track.FilePath, ".lrc");
                await File.WriteAllTextAsync(lrcPath, lyricsText, System.Text.Encoding.UTF8);
            }

            track.HasLyrics = !string.IsNullOrWhiteSpace(lyricsText);
            track.FileModifiedUtcTicks = File.GetLastWriteTimeUtc(track.FilePath).Ticks;

            // Re-save library and notify UI
            ScheduleLibrarySave();
            TrackLyricsUpdated?.Invoke(this, track);
            ScheduleDerivedCollectionsRefresh();

            // Resume playback if it was playing
            if (wasPlaying)
            {
                _playbackService.Value.Play(track);
                _playbackService.Value.Seek(lastPosition);
            }

            return true;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to update lyrics for {track.FilePath}");
            return false;
        }
    }

    public async Task<bool> RemoveTrackAsync(TrackModel track)
    {
        if (track == null)
        {
            return false;
        }

        try
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                await dispatcher.InvokeAsync(() =>
                {
                    Tracks.Remove(track);
                    _trackIndex.Remove(track.FilePath);
                });
            }
            else
            {
                Tracks.Remove(track);
                _trackIndex.Remove(track.FilePath);
            }

            ScheduleLibrarySave();
            ScheduleDerivedCollectionsRefresh();
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to remove track {FilePath} from library", track.FilePath);
            return false;
        }
    }

    private bool NeedsMetadataRefresh(string filePath)
    {
        if (!_trackIndex.TryGetValue(filePath, out var existingTrack))
            return true;

        return existingTrack.FileModifiedUtcTicks != File.GetLastWriteTimeUtc(filePath).Ticks;
    }

    private bool NeedsMetadataRefresh(string filePath, long currentFileTicks)
    {
        if (!_trackIndex.TryGetValue(filePath, out var existingTrack))
            return true;

        return existingTrack.FileModifiedUtcTicks != currentFileTicks;
    }

    #endregion

    #region Album Artwork Extraction & Disk Caching

    public BitmapImage? GetAlbumArt(TrackModel? track, int decodeWidth = 0)
    {
        if (track == null) return null;
        if (!string.IsNullOrEmpty(track.AlbumArtPath) && File.Exists(track.AlbumArtPath))
        {
            try
            {
                int effectiveDecodeWidth = decodeWidth <= 0
                    ? MediaArtworkSize.MainCover
                    : Math.Clamp(decodeWidth, 1, MediaArtworkSize.MainCover);

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(track.AlbumArtPath, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = effectiveDecodeWidth;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
            }
        }
        return null;
    }

    private static string GetHash(byte[] data)
    {
        if (data.Length <= 32 * 1024)
        {
            Span<byte> hash = stackalloc byte[16];
            System.Security.Cryptography.MD5.HashData(data, hash);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
        else
        {
            // For larger data, compute MD5 of a combined sample: first 16KB + last 16KB + data length
            var sample = new byte[32 * 1024 + sizeof(int)];
            Array.Copy(data, 0, sample, 0, 16 * 1024);
            Array.Copy(data, data.Length - 16 * 1024, sample, 16 * 1024, 16 * 1024);
            byte[] lengthBytes = BitConverter.GetBytes(data.Length);
            Array.Copy(lengthBytes, 0, sample, 32 * 1024, lengthBytes.Length);

            Span<byte> hash = stackalloc byte[16];
            System.Security.Cryptography.MD5.HashData(sample, hash);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }

    #endregion

    #region Derived Album & Artist Hierarchical Projections

    private async Task RefreshDerivedCollectionsAsync()
    {
        var trackSnapshot = await System.Windows.Application.Current.Dispatcher.InvokeAsync(() => Tracks.ToList());
        var snapshot = await Task.Run(() =>
        {
            var tempAlbums = new List<LibraryAlbum>();
            var tempArtists = new List<LibraryArtist>();

            var albumGroups = trackSnapshot.GroupBy(t => new { t.Artist, t.Album });
            foreach (var group in albumGroups)
            {
                var albumTracks = group.ToList();
                var album = new LibraryAlbum
                {
                    Title = group.Key.Album,
                    Artist = group.Key.Artist,
                    Songs = albumTracks.OrderBy(t => t.TrackNumber).ToList(),
                    HasLyrics = albumTracks.Any(t => t.HasLyrics)
                };
                album.RefreshSearchIndex();

                var trackWithArt = albumTracks.FirstOrDefault(t => !string.IsNullOrEmpty(t.AlbumArtPath));
                if (trackWithArt != null)
                {
                    album.ArtPath = trackWithArt.AlbumArtPath;
                }

                tempAlbums.Add(album);
            }

            var artistTrackMap = new Dictionary<string, List<TrackModel>>(StringComparer.OrdinalIgnoreCase);

            foreach (var track in trackSnapshot)
            {
                foreach (var artistName in track.GetAllArtists())
                {
                    if (!artistTrackMap.TryGetValue(artistName, out var list))
                    {
                        list = new List<TrackModel>();
                        artistTrackMap[artistName] = list;
                    }
                    list.Add(track);
                }
            }

            foreach (var kvp in artistTrackMap)
            {
                var artistTracks = kvp.Value;
                var artist = new LibraryArtist
                {
                    Name = kvp.Key,
                    Songs = artistTracks,
                    HasLyrics = artistTracks.Any(t => t.HasLyrics)
                };
                artist.RefreshSearchIndex();

                var trackWithArt = artistTracks.FirstOrDefault(t => !string.IsNullOrEmpty(t.AlbumArtPath));
                if (trackWithArt != null)
                {
                    artist.ArtPath = trackWithArt.AlbumArtPath;
                }

                tempArtists.Add(artist);
            }

            return (
                Albums: tempAlbums.OrderBy(x => x.Title).ToList(),
                Artists: tempArtists.OrderBy(x => x.Name).ToList()
            );
        });

        await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
        {
            Albums.ReplaceAll(snapshot.Albums);
            Artists.ReplaceAll(snapshot.Artists);
        });
    }

    private void ScheduleDerivedCollectionsRefresh(int delayMilliseconds = 500)
    {
        _derivedRefreshCts?.Cancel();
        _derivedRefreshCts?.Dispose();
        _derivedRefreshCts = new CancellationTokenSource();
        var token = _derivedRefreshCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delayMilliseconds);
                if (!token.IsCancellationRequested)
                {
                    await RefreshDerivedCollectionsAsync();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to refresh derived library collections");
            }
        });
    }

    #endregion

    #region JSON Storage Persistence & Fast Lookup Index

    private async Task LoadLibraryAsync()
    {
        try
        {
            if (File.Exists(LibraryFilePath))
            {
                var json = await File.ReadAllTextAsync(LibraryFilePath);
                var tracks = await Task.Run(() =>
                {
                    var list = System.Text.Json.JsonSerializer.Deserialize<List<TrackModel>>(json);
                    if (list != null)
                    {
                        foreach (var track in list)
                        {
                            track.RefreshSearchIndex();
                        }
                    }
                    return list;
                });

                if (tracks != null)
                {
                    // Load tracks in a single batch to minimize UI thread overhead
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        Tracks.ReplaceAll(tracks);
                    });
                    RebuildTrackIndex();
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to load music library.");
        }
    }

    public async Task SaveLibraryAsync()
    {
        try
        {
            var directory = Path.GetDirectoryName(LibraryFilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            List<TrackModel> snapshot;
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                snapshot = await dispatcher.InvokeAsync(() => Tracks.ToList());
            }
            else
            {
                snapshot = Tracks.ToList();
            }

            var options = new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = false,
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            };
            var json = System.Text.Json.JsonSerializer.Serialize(snapshot, options);
            var tempPath = LibraryFilePath + ".tmp";
            await File.WriteAllTextAsync(tempPath, json);
            File.Move(tempPath, LibraryFilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to save music library.");
        }
    }

    private void RebuildTrackIndex()
    {
        _trackIndex.Clear();
        foreach (var track in Tracks)
        {
            _trackIndex[track.FilePath] = track;
        }
    }

    private void ScheduleLibrarySave(int delayMilliseconds = 1000)
    {
        _saveLibraryCts?.Cancel();
        _saveLibraryCts?.Dispose();
        _saveLibraryCts = new CancellationTokenSource();
        var token = _saveLibraryCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delayMilliseconds);
                if (!token.IsCancellationRequested)
                {
                    await SaveLibraryAsync();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to save music library");
            }
        });
    }

    #endregion

    #region Monitored Folder Resolution & Extension Filtering

    public bool IsPathExcluded(string path)
    {
        return IsPathExcluded(Path.GetFullPath(path), GetNormalizedExclusions());
    }

    private bool IsInMonitoredFolders(string path)
    {
        return IsInMonitoredFolders(Path.GetFullPath(path), GetNormalizedMonitoredFolders());
    }

    private List<string> GetNormalizedExclusions()
    {
        var exclusions = _settingsService.Current.ExcludedLibraryPaths;
        if (exclusions == null || exclusions.Count == 0) return new List<string>();

        var list = new List<string>();
        foreach (var exclusion in exclusions)
        {
            if (EnvironmentPathResolver.TryResolve(exclusion, out string resolvedPath))
            {
                list.Add(resolvedPath.Replace('\\', '/'));
            }
            else
            {
                Logger.Warn($"Failed to normalize exclusion path: {exclusion}");
            }
        }
        return list;
    }

    private List<string> GetNormalizedMonitoredFolders()
    {
        var folders = _settingsService.Current.MusicLibraryFolders;
        if (folders == null || folders.Count == 0) return new List<string>();

        var hiddenFolders = _settingsService.Current.HiddenMusicLibraryFolders;
        var list = new List<string>();
        foreach (var folder in folders)
        {
            if (hiddenFolders != null && hiddenFolders.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (EnvironmentPathResolver.TryResolve(folder, out string resolvedPath))
            {
                list.Add(resolvedPath.Replace('\\', '/'));
            }
            else
            {
                Logger.Warn($"Failed to normalize monitored folder: {folder}");
            }
        }
        return list;
    }

    private bool IsPathExcluded(string path, List<string> normalizedExclusions)
    {
        if (normalizedExclusions == null || normalizedExclusions.Count == 0) return false;

        string normalizedPath = path.Replace('\\', '/');
        foreach (var exclusion in normalizedExclusions)
        {
            if (normalizedPath.Equals(exclusion, StringComparison.OrdinalIgnoreCase) ||
                normalizedPath.StartsWith(exclusion + "/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private bool IsInMonitoredFolders(string path, List<string> normalizedFolders)
    {
        if (normalizedFolders == null || normalizedFolders.Count == 0) return false;

        string normalizedPath = path.Replace('\\', '/');
        foreach (var folder in normalizedFolders)
        {
            if (normalizedPath.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase) ||
                normalizedPath.Equals(folder, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public void CleanAndRefreshLibrary()
    {
        var exclusions = GetNormalizedExclusions();
        var folders = GetNormalizedMonitoredFolders();
        var remainingTracks = Tracks
            .Where(t => File.Exists(t.FilePath) &&
                        !IsPathExcluded(t.FilePath, exclusions) &&
                        IsInMonitoredFolders(t.FilePath, folders))
            .ToList();
        if (remainingTracks.Count != Tracks.Count)
        {
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                Tracks.ReplaceAll(remainingTracks);
            });
            RebuildTrackIndex();
            ScheduleLibrarySave();
            ScheduleDerivedCollectionsRefresh();
        }
    }

    private bool IsSupportedLibraryFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var ext = Path.GetExtension(path);
        return !string.IsNullOrEmpty(ext) && _supportedExtensionsSet.Contains(ext);
    }

    #endregion

    #region Playback Metrics & Play Count Recording

    public void RecordPlayback(TrackModel track)
    {
        ArgumentNullException.ThrowIfNull(track);

        TrackModel libraryTrack = _trackIndex.TryGetValue(track.FilePath, out TrackModel? indexedTrack)
            ? indexedTrack
            : track;

        libraryTrack.PlayCount++;
        if (!ReferenceEquals(libraryTrack, track))
        {
            track.PlayCount = libraryTrack.PlayCount;
        }

        ScheduleLibrarySave();
        TrackPlayCountUpdated?.Invoke(this, libraryTrack);
    }

    #endregion

    #region Resilient File I/O & IO-Lock Retry Utilities

    private static async Task SaveTagFileWithRetryAsync(string filePath, Action<TagLib.File> applyChanges, int maxAttempts = 5)
    {
        // Ensure file is not read-only before starting retries.
        var attributes = File.GetAttributes(filePath);
        if ((attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly)
        {
            File.SetAttributes(filePath, attributes & ~FileAttributes.ReadOnly);
        }

        for (int attempt = 1; ; attempt++)
        {
            TagLib.File? file = null;
            try
            {
                file = TagLib.File.Create(filePath);
                applyChanges(file);
                file.Save();
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts && (ex is UnauthorizedAccessException || ex is IOException))
            {
                await Task.Delay(250 * attempt);
            }
            finally
            {
                file?.Dispose();
            }
        }
    }

    private static async Task WaitForFileAvailabilityAsync(string filePath, int maxAttempts = 20, int delayMilliseconds = 100)
    {
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                return;
            }
            catch (IOException) when (attempt < maxAttempts - 1)
            {
                await Task.Delay(delayMilliseconds);
            }
            catch (UnauthorizedAccessException) when (attempt < maxAttempts - 1)
            {
                await Task.Delay(delayMilliseconds);
            }
        }
    }

    #endregion

    #region Resource Cleanup & Watcher Teardown

    public void Dispose()
    {
        foreach (var watcher in _watchers)
        {
            watcher.Dispose();
        }
        _watchers.Clear();
        _debounceCts?.Cancel();
        _debounceCts?.Dispose();
        _derivedRefreshCts?.Cancel();
        _derivedRefreshCts?.Dispose();
        _saveLibraryCts?.Cancel();
        _saveLibraryCts?.Dispose();
        foreach (LibraryAlbum album in Albums)
        {
            album.Dispose();
        }
        foreach (LibraryArtist artist in Artists)
        {
            artist.Dispose();
        }
        _scanSemaphore.Dispose();
    }

    #endregion
}
