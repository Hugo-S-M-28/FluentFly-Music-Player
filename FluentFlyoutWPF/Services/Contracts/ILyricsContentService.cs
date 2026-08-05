using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Contracts;

public interface ILyricsContentService
{
    string LoadText(TrackModel track);
    string LoadTextFile(string path);
}
