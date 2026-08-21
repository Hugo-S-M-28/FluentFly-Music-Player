using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Storage.Streams;

namespace FluentFlyoutWPF.Contracts;

#region Media Artwork Result Definition

public readonly record struct MediaArtworkResult(
    BitmapImage? Image,
    int ContentHash);

#endregion

#region Media Artwork Service Contract

public interface IMediaArtworkService
{
    #region Artwork Ingestion Operations

    Task<MediaArtworkResult> LoadPathAsync(
        string? path,
        int decodeWidth,
        CancellationToken cancellationToken);

    Task<MediaArtworkResult> LoadThumbnailAsync(
        IRandomAccessStreamReference? source,
        int decodeWidth,
        CancellationToken cancellationToken);

    void Invalidate(string path);

    #endregion
}

#endregion
