using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Services;

#region Lyric Word & Line Models

public readonly struct LyricWord : IEquatable<LyricWord>
{
    public TimeSpan Time { get; init; }
    public string Text { get; init; }

    public LyricWord(TimeSpan time, string text)
    {
        Time = time;
        Text = text;
    }

    public bool Equals(LyricWord other) => Time == other.Time && string.Equals(Text, other.Text, StringComparison.Ordinal);
    public override bool Equals(object? obj) => obj is LyricWord other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Time, Text);

    public static bool operator ==(LyricWord left, LyricWord right) => left.Equals(right);
    public static bool operator !=(LyricWord left, LyricWord right) => !left.Equals(right);
}

public sealed partial class LyricLine : ObservableObject
{
    public TimeSpan Time { get; init; }
    public string Text { get; init; } = string.Empty;
    public IReadOnlyList<LyricWord>? Words { get; init; }

    [ObservableProperty]
    private bool isActive;
}

#endregion

public class LyricsService : ILyricsContentService
{
    #region Synchronized LRC Parsing Patterns & State

    private static readonly Regex TimestampRegex = new(@"\[(?<time>\d{1,3}:\d{2}(?:[:\.]\d{1,3})?)\]", RegexOptions.Compiled);
    private static readonly Regex WordTimestampRegex = new(@"<(?<time>\d{1,3}:\d{2}(?:[:\.]\d{1,3})?)>(?<text>[^<]*)", RegexOptions.Compiled);

    #endregion

    #region Lyric Text Loading & Tag Extraction (Synchronous / Async)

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

    public async Task<string> LoadTextAsync(TrackModel track, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(track);

        string lrcPath = Path.ChangeExtension(track.FilePath, ".lrc");
        if (File.Exists(lrcPath))
        {
            return await File.ReadAllTextAsync(lrcPath, Encoding.UTF8, cancellationToken);
        }

        if (!File.Exists(track.FilePath))
        {
            return string.Empty;
        }

        return await Task.Run(() =>
        {
            if (cancellationToken.IsCancellationRequested) return string.Empty;

            try
            {
                using TagLib.File file = TagLib.File.Create(track.FilePath);
                return file.Tag?.Lyrics ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }, cancellationToken);
    }

    #endregion

    #region LRC Parsing Methods & Time Helpers

    public static bool TryParseLrcTimeSpan(string timeString, out TimeSpan timeSpan)
    {
        timeSpan = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(timeString)) return false;

        var parts = timeString.Split(new[] { ':', '.' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 &&
            int.TryParse(parts[0], out int minutes) &&
            int.TryParse(parts[1], out int seconds))
        {
            int ms = 0;
            if (parts.Length >= 3 && int.TryParse(parts[2], out int fraction))
            {
                ms = parts[2].Length switch
                {
                    1 => fraction * 100,
                    2 => fraction * 10,
                    3 => fraction,
                    _ => fraction
                };
            }
            timeSpan = new TimeSpan(0, 0, minutes, seconds, ms);
            return true;
        }

        return TimeSpan.TryParse("00:" + timeString, out timeSpan);
    }

    public List<LyricLine> ParseLrc(string filePath)
    {
        if (!File.Exists(filePath)) return new List<LyricLine>();

        try
        {
            var text = File.ReadAllText(filePath, Encoding.UTF8);
            return ParseLrcText(text);
        }
        catch (Exception ex)
        {
            NLog.LogManager.GetCurrentClassLogger().Error(ex, "Failed to parse .lrc file");
            return new List<LyricLine>();
        }
    }

    public List<LyricLine> ParseLrcText(string lrcText)
    {
        var lyrics = new List<LyricLine>();
        if (string.IsNullOrWhiteSpace(lrcText)) return lyrics;

        var lines = lrcText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var trimmedLine = line.Trim();
            var matches = TimestampRegex.Matches(trimmedLine);
            if (matches.Count > 0)
            {
                string rawText = TimestampRegex.Replace(trimmedLine, "").Trim();

                var words = new List<LyricWord>();
                var wordMatches = WordTimestampRegex.Matches(rawText);
                if (wordMatches.Count > 0)
                {
                    foreach (Match wordMatch in wordMatches)
                    {
                        if (TryParseLrcTimeSpan(wordMatch.Groups["time"].Value, out var wordTime))
                        {
                            words.Add(new LyricWord
                            {
                                Time = wordTime,
                                Text = wordMatch.Groups["text"].Value
                            });
                        }
                    }

                    rawText = WordTimestampRegex.Replace(rawText, "${text}");
                }

                foreach (Match match in matches)
                {
                    if (TryParseLrcTimeSpan(match.Groups["time"].Value, out var time))
                    {
                        lyrics.Add(new LyricLine
                        {
                            Time = time,
                            Text = rawText,
                            Words = words.Count > 0 ? words : null
                        });
                    }
                }
            }
        }

        if (lyrics.Count == 0)
        {
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed))
                {
                    lyrics.Add(new LyricLine
                    {
                        Time = TimeSpan.Zero,
                        Text = trimmed,
                        Words = null
                    });
                }
            }
        }

        return lyrics.OrderBy(l => l.Time).ToList();
    }

    #endregion

    #region File System LRC Search

    public string? FindLrcFile(string audioFilePath)
    {
        if (string.IsNullOrWhiteSpace(audioFilePath)) return null;

        var lrcPath = Path.ChangeExtension(audioFilePath, ".lrc");
        if (File.Exists(lrcPath)) return lrcPath;

        try
        {
            var directory = Path.GetDirectoryName(audioFilePath);
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
            {
                var fileNameWithoutExt = Path.GetFileNameWithoutExtension(audioFilePath);
                var exactLrc = Path.Combine(directory, fileNameWithoutExt + ".lrc");
                if (File.Exists(exactLrc)) return exactLrc;

                var matches = Directory.GetFiles(directory, "*.lrc");
                foreach (var match in matches)
                {
                    if (string.Equals(Path.GetFileNameWithoutExtension(match), fileNameWithoutExt, StringComparison.OrdinalIgnoreCase))
                    {
                        return match;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            NLog.LogManager.GetCurrentClassLogger().Error(ex, "Error searching for .lrc file");
        }

        return null;
    }

    #endregion
}
