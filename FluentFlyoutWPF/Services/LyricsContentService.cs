using System.IO;
using System.Text;

namespace FluentFlyoutWPF.Services;

/// <summary>
/// Loads lyrics only for the active/editor track; library models retain only HasLyrics.
/// </summary>
public sealed class LyricsContentService : ILyricsContentService
{
    public string LoadTextFile(string path) => File.ReadAllText(path, Encoding.UTF8);

    public string LoadText(TrackModel track)
    {
        ArgumentNullException.ThrowIfNull(track);

        string lrcPath = Path.ChangeExtension(track.FilePath, ".lrc");
        if (File.Exists(lrcPath))
        {
            return LoadTextFile(lrcPath);
        }

        if (!File.Exists(track.FilePath))
        {
            return string.Empty;
        }

        try
        {
            using TagLib.File file = TagLib.File.Create(track.FilePath);
            return file.Tag?.Lyrics ?? string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }
}
