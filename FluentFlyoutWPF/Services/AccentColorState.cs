using System.Windows.Media;

namespace FluentFlyoutWPF.Services;

/// <summary>
/// Thread-safe state for the latest reliable album-art accent.
/// Image processing remains in BitmapHelper; color consumers depend on this
/// focused state instead of the image utility's implementation details.
/// </summary>
public static class AccentColorState
{
    private static readonly object SyncRoot = new();
    private static SolidColorBrush? _albumArtAccentBrush;
    private static bool _hasReliableAlbumArtAccent;

    public static SolidColorBrush? AlbumArtAccentBrush
    {
        get
        {
            lock (SyncRoot)
            {
                return _albumArtAccentBrush;
            }
        }
    }

    public static bool HasReliableAlbumArtAccent
    {
        get
        {
            lock (SyncRoot)
            {
                return _hasReliableAlbumArtAccent;
            }
        }
    }

    public static void SetAlbumArtAccent(
        SolidColorBrush? brush,
        bool isReliable)
    {
        lock (SyncRoot)
        {
            if (!isReliable || brush is null)
            {
                _albumArtAccentBrush = null;
                _hasReliableAlbumArtAccent = false;
                return;
            }

            var frozenBrush = brush.IsFrozen ? brush : brush.CloneCurrentValue();
            if (!frozenBrush.IsFrozen)
            {
                frozenBrush.Freeze();
            }

            _albumArtAccentBrush = frozenBrush;
            _hasReliableAlbumArtAccent = true;
        }
    }

    public static void Clear() => SetAlbumArtAccent(null, false);
}
