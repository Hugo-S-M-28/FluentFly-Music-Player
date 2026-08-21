using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Contracts;
using Windows.Storage.Streams;

namespace FluentFlyoutWPF.Services;

public sealed class MediaArtworkService : IMediaArtworkService, IMediaArtworkAnalysisService
{
    #region Constants & Cache State

    public const long DefaultBudgetBytes = 24L * 1024 * 1024;

    private readonly ConcurrentDictionary<string, Lazy<Task<MediaArtworkResult>>> _inflight =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _cacheSync = new();
    private readonly Dictionary<CacheKey, LinkedListNode<CacheEntry>> _cache = new();
    private readonly LinkedList<CacheEntry> _lru = new();
    private long _retainedBytes;

    #endregion

    #region Artwork Service Initialization & Budget Properties

    public MediaArtworkService() : this(DefaultBudgetBytes)
    {
    }

    internal MediaArtworkService(long budgetBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(budgetBytes);
        BudgetBytes = budgetBytes;
    }

    internal long BudgetBytes { get; }
    internal long RetainedBytes { get { lock (_cacheSync) return _retainedBytes; } }
    internal int CacheCount { get { lock (_cacheSync) return _cache.Count; } }

    #endregion

    #region Public Loading API (Path & Thumbnail)

    public Task<MediaArtworkResult> LoadPathAsync(
        string? path,
        int decodeWidth,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(path) || decodeWidth < 0)
        {
            return Task.FromResult(default(MediaArtworkResult));
        }

        string normalizedPath;
        try
        {
            normalizedPath = Path.GetFullPath(path);
        }
        catch (Exception)
        {
            return Task.FromResult(default(MediaArtworkResult));
        }

        string requestKey = $"path|{normalizedPath}|{decodeWidth}";
        return AwaitSharedAsync(
            requestKey,
            () => Task.Run(() => LoadPathCoreAsync(normalizedPath, decodeWidth)),
            cancellationToken);
    }

    public Task<MediaArtworkResult> LoadThumbnailAsync(
        IRandomAccessStreamReference? source,
        int decodeWidth,
        CancellationToken cancellationToken)
    {
        if (source is null || decodeWidth < 0)
        {
            return Task.FromResult(default(MediaArtworkResult));
        }

        string requestKey = $"thumbnail|{source.GetHashCode()}|{decodeWidth}";
        return AwaitSharedAsync(
            requestKey,
            () => Task.Run(() => LoadThumbnailCoreAsync(source, decodeWidth)),
            cancellationToken);
    }

    public void Invalidate(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        string normalizedPath;
        try
        {
            normalizedPath = Path.GetFullPath(path);
        }
        catch (Exception)
        {
            return;
        }

        lock (_cacheSync)
        {
            foreach (LinkedListNode<CacheEntry> node in _lru
                         .Where(entry => string.Equals(
                             entry.Key.Origin,
                             normalizedPath,
                             StringComparison.OrdinalIgnoreCase))
                         .Select(entry => _cache[entry.Key])
                         .ToArray())
            {
                RemoveCacheEntry(node);
            }
        }
    }

    #endregion

    #region In-Flight Task Coalescing

    private async Task<MediaArtworkResult> AwaitSharedAsync(
        string requestKey,
        Func<Task<MediaArtworkResult>> factory,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return default;
        }

        Lazy<Task<MediaArtworkResult>> lazy = _inflight.GetOrAdd(
            requestKey,
            _ => new Lazy<Task<MediaArtworkResult>>(
                factory,
                LazyThreadSafetyMode.ExecutionAndPublication));
        try
        {
            Task<MediaArtworkResult> sharedTask = lazy.Value;
            if (!cancellationToken.CanBeCanceled)
            {
                return await sharedTask.ConfigureAwait(false);
            }

            var cancellationSignal = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using CancellationTokenRegistration registration = cancellationToken.Register(
                static state => ((TaskCompletionSource)state!).TrySetResult(),
                cancellationSignal);

            Task completedTask = await Task.WhenAny(
                sharedTask,
                cancellationSignal.Task).ConfigureAwait(false);
            if (!ReferenceEquals(completedTask, sharedTask))
            {
                return default;
            }

            return await sharedTask.ConfigureAwait(false);
        }
        finally
        {
            if (lazy.IsValueCreated && lazy.Value.IsCompleted)
            {
                _inflight.TryRemove(new KeyValuePair<string, Lazy<Task<MediaArtworkResult>>>(requestKey, lazy));
            }
        }
    }

    #endregion

    #region Core Decoding & Hash Computation

    private async Task<MediaArtworkResult> LoadPathCoreAsync(string path, int decodeWidth)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists)
            {
                return default;
            }

            long version = HashCode.Combine(file.LastWriteTimeUtc.Ticks, file.Length);
            var key = new CacheKey(path, decodeWidth, version);
            if (TryGetCached(key, out MediaArtworkResult cached))
            {
                return cached;
            }

            byte[] bytes = await File.ReadAllBytesAsync(path).ConfigureAwait(false);
            return DecodeAndCache(key, bytes, decodeWidth);
        }
        catch (Exception)
        {
            return default;
        }
    }

    private async Task<MediaArtworkResult> LoadThumbnailCoreAsync(
        IRandomAccessStreamReference source,
        int decodeWidth)
    {
        try
        {
            using IRandomAccessStreamWithContentType randomAccess = await source.OpenReadAsync();
            await using Stream input = randomAccess.AsStreamForRead();
            using var buffered = new MemoryStream();
            await input.CopyToAsync(buffered).ConfigureAwait(false);
            byte[] bytes = buffered.ToArray();
            int contentHash = ComputeContentHash(bytes);
            var key = new CacheKey($"thumbnail:{contentHash}", decodeWidth, bytes.LongLength);
            if (TryGetCached(key, out MediaArtworkResult cached))
            {
                return cached;
            }
            return DecodeAndCache(key, bytes, decodeWidth, contentHash);
        }
        catch (Exception)
        {
            return default;
        }
    }

    private MediaArtworkResult DecodeAndCache(
        CacheKey key,
        byte[] bytes,
        int decodeWidth,
        int? knownHash = null)
    {
        int contentHash = knownHash ?? ComputeContentHash(bytes);
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (decodeWidth > 0)
            {
                image.DecodePixelWidth = decodeWidth;
            }
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            var result = new MediaArtworkResult(image, contentHash);
            AddCached(key, result);
            return result;
        }
        catch (Exception)
        {
            return new MediaArtworkResult(null, contentHash);
        }
    }

    private static int ComputeContentHash(ReadOnlySpan<byte> bytes)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(bytes, hash);
        return BitConverter.ToInt32(hash);
    }

    #endregion

    #region LRU Cache Management

    private bool TryGetCached(CacheKey key, out MediaArtworkResult result)
    {
        lock (_cacheSync)
        {
            if (_cache.TryGetValue(key, out LinkedListNode<CacheEntry>? node))
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                result = node.Value.Result;
                return true;
            }
        }
        result = default;
        return false;
    }

    private void AddCached(CacheKey key, MediaArtworkResult result)
    {
        if (result.Image is null)
        {
            return;
        }

        long retainedBytes = Math.Max(
            1,
            (long)result.Image.PixelWidth * result.Image.PixelHeight * 4);
        lock (_cacheSync)
        {
            if (_cache.TryGetValue(key, out LinkedListNode<CacheEntry>? existing))
            {
                _lru.Remove(existing);
                _lru.AddFirst(existing);
                return;
            }

            var entry = new CacheEntry(key, result, retainedBytes);
            LinkedListNode<CacheEntry> node = _lru.AddFirst(entry);
            _cache.Add(key, node);
            _retainedBytes += retainedBytes;
            while (_retainedBytes > BudgetBytes && _lru.Last is { } last)
            {
                RemoveCacheEntry(last);
            }
        }
    }

    private void RemoveCacheEntry(LinkedListNode<CacheEntry> node)
    {
        _lru.Remove(node);
        _cache.Remove(node.Value.Key);
        _retainedBytes -= node.Value.RetainedBytes;
    }

    #endregion

    #region Internal Types & Cache Records

    private readonly record struct CacheKey(string Origin, int DecodeWidth, long Version);
    private sealed record CacheEntry(CacheKey Key, MediaArtworkResult Result, long RetainedBytes);

    #endregion

    #region IMediaArtworkAnalysisService Implementation

    public int GetContentHash(BitmapSource? image) => BitmapHelper.GetBitmapContentHash(image);

    public bool IsReliable(BitmapSource image) => BitmapHelper.IsReliableAlbumArt(image);

    public bool IsNearlyFlat(byte[] pixels, int width, int height) =>
        BitmapHelper.IsNearlyFlat(pixels, width, height);

    public IReadOnlyList<SolidColorBrush> GetDominantColors(
        BitmapSource image,
        int count,
        string cacheKey) => BitmapHelper.GetDominantColors(image, count, cacheKey);

    public void SetCurrent(BitmapImage? image) => BitmapHelper.SetCurrentBitmap(image);

    public IReadOnlyList<SolidColorBrush> GetCurrentDominantColors(int count) =>
        BitmapHelper.GetDominantColors(count);

    #endregion
}
