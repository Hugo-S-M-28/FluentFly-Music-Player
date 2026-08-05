using System.IO;
using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Services;

/// <summary>
/// Process-wide byte-budgeted LRU for immutable decoded artwork.
/// </summary>
public sealed class ArtworkCache : IArtworkCache
{
    public const long DefaultBudgetBytes = 32L * 1024 * 1024;
    public static ArtworkCache Shared { get; } = new(DefaultBudgetBytes);

    private readonly object _sync = new();
    private readonly Dictionary<string, LinkedListNode<Entry>> _entries =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<Entry> _lru = new();
    private long _retainedBytes;

    public ArtworkCache(long budgetBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(budgetBytes);
        BudgetBytes = budgetBytes;
    }

    public long BudgetBytes { get; }
    public long RetainedBytes { get { lock (_sync) return _retainedBytes; } }
    public int Count { get { lock (_sync) return _entries.Count; } }

    public BitmapImage? GetFromFile(string? path, int decodeWidth)
    {
        if (string.IsNullOrWhiteSpace(path) || decodeWidth < 0 || !File.Exists(path))
        {
            return null;
        }

        string normalizedPath = Path.GetFullPath(path);
        long modifiedTicks = File.GetLastWriteTimeUtc(normalizedPath).Ticks;
        string key = $"{normalizedPath}|{decodeWidth}|{modifiedTicks}";

        lock (_sync)
        {
            if (_entries.TryGetValue(key, out LinkedListNode<Entry>? cachedNode))
            {
                _lru.Remove(cachedNode);
                _lru.AddFirst(cachedNode);
                return cachedNode.Value.Image;
            }
        }

        BitmapImage? image = LoadFrozen(normalizedPath, decodeWidth);
        if (image is null)
        {
            return null;
        }

        long estimatedBytes = Math.Max(1L, (long)image.PixelWidth * image.PixelHeight * 4);
        lock (_sync)
        {
            if (_entries.TryGetValue(key, out LinkedListNode<Entry>? existingNode))
            {
                _lru.Remove(existingNode);
                _lru.AddFirst(existingNode);
                return existingNode.Value.Image;
            }

            var node = _lru.AddFirst(new Entry(key, normalizedPath, image, estimatedBytes));
            _entries.Add(key, node);
            _retainedBytes += estimatedBytes;
            TrimToBudget();
        }

        return image;
    }

    public void Invalidate(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        string normalizedPath = Path.GetFullPath(path);
        lock (_sync)
        {
            foreach (LinkedListNode<Entry> node in _lru
                         .Where(entry => string.Equals(entry.Path, normalizedPath, StringComparison.OrdinalIgnoreCase))
                         .Select(entry => _entries[entry.Key])
                         .ToArray())
            {
                Remove(node);
            }
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _entries.Clear();
            _lru.Clear();
            _retainedBytes = 0;
        }
    }

    private void TrimToBudget()
    {
        while (_retainedBytes > BudgetBytes && _lru.Last is { } node)
        {
            Remove(node);
        }
    }

    private void Remove(LinkedListNode<Entry> node)
    {
        _lru.Remove(node);
        _entries.Remove(node.Value.Key);
        _retainedBytes -= node.Value.EstimatedBytes;
    }

    private static BitmapImage? LoadFrozen(string path, int decodeWidth)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 16 * 1024,
                FileOptions.SequentialScan);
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
            return image;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private sealed record Entry(
        string Key,
        string Path,
        BitmapImage Image,
        long EstimatedBytes);
}
