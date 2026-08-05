using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Contracts;

public interface IArtworkCache
{
    long BudgetBytes { get; }
    long RetainedBytes { get; }
    int Count { get; }
    BitmapImage? GetFromFile(string? path, int decodeWidth);
    void Invalidate(string path);
    void Clear();
}
