using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Contracts;

public interface IMediaArtworkAnalysisService
{
    int GetContentHash(BitmapSource? image);
    bool IsReliable(BitmapSource image);
    bool IsNearlyFlat(byte[] pixels, int width, int height);
    IReadOnlyList<SolidColorBrush> GetDominantColors(BitmapSource image, int count, string cacheKey);
    void SetCurrent(BitmapImage? image);
    IReadOnlyList<SolidColorBrush> GetCurrentDominantColors(int count);
}
