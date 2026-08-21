using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Contracts;

#region Next Up Presentation Contracts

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

#endregion
