using FluentFlyoutWPF.Classes;

namespace FluentFlyoutWPF.Models;

/// <summary>
/// Resolves the lyric line that belongs to a playback position.
/// The collection is expected to be ordered by timestamp, as produced by
/// <see cref="LyricsService"/>.
/// </summary>
public sealed class LyricsTimelineModel
{
    public LyricLine? ResolveActiveLine(
        IReadOnlyList<LyricLine> lines,
        TimeSpan position)
    {
        if (lines.Count == 0 || position < lines[0].Time)
        {
            return null;
        }

        int low = 0;
        int high = lines.Count - 1;
        int activeIndex = -1;

        while (low <= high)
        {
            int middle = low + ((high - low) / 2);
            if (lines[middle].Time <= position)
            {
                activeIndex = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return activeIndex >= 0 ? lines[activeIndex] : null;
    }
}
