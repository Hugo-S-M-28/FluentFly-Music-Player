using System;
using System.Collections.Generic;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.Models;

/// <summary>
/// Resolves the active lyric line and index that belongs to a playback position.
/// The collection is expected to be ordered by timestamp, as produced by <see cref="LyricsService"/>.
/// </summary>
public sealed class LyricsTimelineModel
{
    #region Static Methods

    /// <summary>
    /// Performs an O(log N) binary search to find the active lyric line index
    /// for the specified position.
    /// Returns -1 if the collection is empty or if position is before the first lyric line.
    /// </summary>
    public static int ResolveActiveLineIndex(
        IReadOnlyList<LyricLine> lines,
        TimeSpan position)
    {
        if (lines == null ||
            lines.Count == 0 ||
            position < lines[0].Time)
        {
            return -1;
        }

        int low = 0;
        int high = lines.Count - 1;
        int result = -1;

        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);

            if (lines[middle].Time <= position)
            {
                result = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return result;
    }

    /// <summary>
    /// Performs an O(log N) binary search to find the active lyric word index
    /// for the specified position within an active line.
    /// </summary>
    public static int ResolveActiveWordIndex(
        IList<LyricWord>? words,
        TimeSpan position,
        bool isLineActive = true)
    {
        if (!isLineActive || words == null || words.Count == 0)
        {
            return -1;
        }

        int low = 0;
        int high = words.Count - 1;
        int best = -1;

        while (low <= high)
        {
            int mid = low + ((high - low) >> 1);
            if (words[mid].Time <= position)
            {
                best = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return best;
    }

    #endregion

    #region Instance Methods

    /// <summary>
    /// Resolves the active lyric line object for the specified position.
    /// </summary>
    public LyricLine? ResolveActiveLine(
        IReadOnlyList<LyricLine> lines,
        TimeSpan position)
    {
        int index = ResolveActiveLineIndex(lines, position);

        return index >= 0 && index < lines.Count
            ? lines[index]
            : null;
    }

    #endregion
}
