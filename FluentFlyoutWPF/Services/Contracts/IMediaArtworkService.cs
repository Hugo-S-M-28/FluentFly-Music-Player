using System.Windows.Media.Imaging;
using Windows.Storage.Streams;

namespace FluentFlyoutWPF.Contracts;

public readonly record struct MediaArtworkResult(BitmapImage? Image, int ContentHash);

public interface IMediaArtworkService
{
    Task<MediaArtworkResult> LoadPathAsync(
        string? path,
        int decodeWidth,
        CancellationToken cancellationToken);

    Task<MediaArtworkResult> LoadThumbnailAsync(
        IRandomAccessStreamReference? source,
        int decodeWidth,
        CancellationToken cancellationToken);

    void Invalidate(string path);
}
