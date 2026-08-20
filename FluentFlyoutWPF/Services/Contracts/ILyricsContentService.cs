using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.Contracts;

public interface ILyricsContentService
{
    string LoadText(TrackModel track);
    string LoadTextFile(string path);
    Task<string> LoadTextAsync(TrackModel track, CancellationToken cancellationToken = default);
    string? FindLrcFile(string audioFilePath);
    List<LyricLine> ParseLrc(string filePath);
    List<LyricLine> ParseLrcText(string lrcText);
}
