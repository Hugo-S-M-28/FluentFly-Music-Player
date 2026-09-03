using System;
using System.Text.RegularExpressions;

namespace FluentFlyoutWPF.Models.WindowsModels;

#region Lyrics Insertion Result

public sealed record LyricsInsertionResult(
    string Lyrics,
    int CaretIndex);

#endregion

#region Edit Track Window Model

public sealed record EditTrackWindowModel
{
    #region Constants & Regex

    private static readonly Regex TimestampRegex = new(
        @"\[(\d+):(\d+)([\.:])(\d+)\]",
        RegexOptions.Compiled);

    #endregion

    #region Header Formatting

    public static string FormatHeaderTitle(
        string? title,
        string fallbackUntitled) =>
        string.IsNullOrWhiteSpace(title) ? fallbackUntitled : title;

    public static string FormatHeaderArtist(
        string? artist,
        string? collaborators,
        string fallbackUnknownArtist)
    {
        bool hasCollaborators = !string.IsNullOrWhiteSpace(collaborators);
        bool hasArtist = !string.IsNullOrWhiteSpace(artist) &&
                         !string.Equals(artist, fallbackUnknownArtist, StringComparison.OrdinalIgnoreCase);

        if (hasCollaborators && hasArtist)
        {
            return $"{artist} (feat. {collaborators})";
        }

        if (hasCollaborators)
        {
            return collaborators!;
        }

        if (hasArtist)
        {
            return artist!;
        }

        return fallbackUnknownArtist;
    }

    public static string FormatHeaderArtist(
        string? artist,
        string fallbackUnknownArtist) =>
        FormatHeaderArtist(artist, null, fallbackUnknownArtist);

    #endregion

    #region Timestamp Operations

    public static bool ContainsTimestamp(string? lyrics) =>
        !string.IsNullOrWhiteSpace(lyrics) && TimestampRegex.IsMatch(lyrics);

    public static LyricsInsertionResult InsertTimestamp(
        string? lyrics,
        int selectionStart,
        int selectionLength,
        TimeSpan position)
    {
        string currentLyrics = lyrics ?? string.Empty;
        int safeStart = Math.Clamp(selectionStart, 0, currentLyrics.Length);
        int safeLength = Math.Clamp(selectionLength, 0, currentLyrics.Length - safeStart);

        string timestamp =
            $"[{(int)position.TotalMinutes:D2}:{position.Seconds:D2}.{position.Milliseconds / 10:D2}] ";

        string updatedLyrics = currentLyrics
            .Remove(safeStart, safeLength)
            .Insert(safeStart, timestamp);

        return new LyricsInsertionResult(
            updatedLyrics,
            safeStart + timestamp.Length);
    }

    #endregion

    #region Synchronization & Timestamp Shifting

    public bool TrySynchronizeLyrics(
        string lyrics,
        double audioPeakMs,
        out string synchronizedLyrics,
        out double offsetMs)
    {
        synchronizedLyrics = lyrics;
        offsetMs = 0;

        Match firstMatch = TimestampRegex.Match(lyrics);
        if (!firstMatch.Success)
        {
            return false;
        }

        int minutes = int.Parse(firstMatch.Groups[1].Value);
        int seconds = int.Parse(firstMatch.Groups[2].Value);
        double fractionMilliseconds = ParseFractionMilliseconds(firstMatch.Groups[4].Value);
        double lyricFirstMs = (minutes * 60000) + (seconds * 1000) + fractionMilliseconds;
        offsetMs = audioPeakMs - lyricFirstMs;
        synchronizedLyrics = ShiftTimestamps(lyrics, offsetMs);
        return true;
    }

    public string ShiftTimestamps(
        string lyrics,
        double offsetMs)
    {
        if (string.IsNullOrWhiteSpace(lyrics))
        {
            return lyrics;
        }

        try
        {
            return TimestampRegex.Replace(lyrics, match =>
            {
                try
                {
                    int minutes = int.Parse(match.Groups[1].Value);
                    int seconds = int.Parse(match.Groups[2].Value);
                    string separator = match.Groups[3].Value;
                    double millis = ParseFractionMilliseconds(match.Groups[4].Value);

                    var time =
                        TimeSpan.FromMinutes(minutes) +
                        TimeSpan.FromSeconds(seconds) +
                        TimeSpan.FromMilliseconds(millis);

                    var shiftedTime =
                        time.Add(TimeSpan.FromMilliseconds(offsetMs));

                    if (shiftedTime < TimeSpan.Zero)
                    {
                        shiftedTime = TimeSpan.Zero;
                    }

                    return $"[{(int)shiftedTime.TotalMinutes:D2}:{shiftedTime.Seconds:D2}{separator}{shiftedTime.Milliseconds / 10:D2}]";
                }
                catch
                {
                    return match.Value;
                }
            });
        }
        catch
        {
            return lyrics;
        }
    }

    private static double ParseFractionMilliseconds(string fraction)
    {
        double milliseconds = int.Parse(fraction);
        return fraction.Length switch
        {
            1 => milliseconds * 100,
            2 => milliseconds * 10,
            _ => milliseconds
        };
    }

    #endregion
}

#endregion
