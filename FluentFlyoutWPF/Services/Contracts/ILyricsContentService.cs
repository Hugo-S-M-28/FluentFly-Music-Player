using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Contracts;

#region Lyrics Content Service Contract

public interface ILyricsContentService
{
    #region Text Loading Operations

    string LoadText(TrackModel track);
    string LoadTextFile(string path);
    Task<string> LoadTextAsync(
        TrackModel track,
        CancellationToken cancellationToken = default);

    #endregion

    #region LRC File Parsing Operations

    string? FindLrcFile(string audioFilePath);
    List<LyricLine> ParseLrc(string filePath);
    List<LyricLine> ParseLrcText(string lrcText);

    #endregion
}

#endregion
