using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Contracts;

#region Media Artwork Analysis Service Contract

public interface IMediaArtworkAnalysisService
{
    #region Image Analysis & Hash Queries

    int GetContentHash(BitmapSource? image);
    bool IsReliable(BitmapSource image);
    bool IsNearlyFlat(byte[] pixels, int width, int height);

    #endregion

    #region Palette & Color Extraction Operations

    IReadOnlyList<SolidColorBrush> GetDominantColors(
        BitmapSource image,
        int count,
        string cacheKey);

    void SetCurrent(BitmapImage? image);
    IReadOnlyList<SolidColorBrush> GetCurrentDominantColors(int count);

    #endregion
}

#endregion
