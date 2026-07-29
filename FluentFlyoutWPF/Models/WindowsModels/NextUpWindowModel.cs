using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Models.WindowsModels;

public sealed record NextUpWindowModel(
    string SongTitle = "",
    string SongArtist = "",
    double MinimumWidth = 280,
    double MaximumWidth = 960,
    double MinimumHeight = 50,
    double FixedContentWidth = 104)
{
    public NextUpWindowLayout CalculateLayout(
        double headerWidth,
        double titleWidth,
        double artistWidth)
    {
        double textWidth = Math.Max(0, Math.Max(titleWidth, artistWidth));
        double width = Math.Clamp(
            Math.Max(0, headerWidth) + textWidth + FixedContentWidth,
            MinimumWidth,
            MaximumWidth);

        return new NextUpWindowLayout(
            WindowWidth: width,
            MinimumHeight: MinimumHeight,
            MaximumWidth: MaximumWidth,
            TextColumnMaxWidth: Math.Max(0, width - Math.Max(0, headerWidth) - FixedContentWidth));
    }
}

public sealed record NextUpWindowLayout(
    double WindowWidth,
    double MinimumHeight,
    double MaximumWidth,
    double TextColumnMaxWidth);

public enum NextUpDisplayMode
{
    UpNext,
    NowPlaying
}

public sealed record NextUpPresentation(
    string Title,
    string Artist,
    BitmapImage? Thumbnail,
    NextUpDisplayMode DisplayMode,
    string HeaderText,
    SolidColorBrush? AccentBrush);
