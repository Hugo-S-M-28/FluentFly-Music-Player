namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record LibraryPageModel(
    double DefaultGridItemSize = 160,
    double DefaultTrackIconSize = 40,
    double DefaultCornerRadius = 12,
    double MinimumGridItemSize = 100,
    double MaximumGridItemSize = 250,
    double MinimumTrackIconSize = 32,
    double MaximumTrackIconSize = 96,
    double MinimumCornerRadius = 0,
    double MaximumCornerRadius = 32,
    double AlphabetNotificationDurationSeconds = 4,
    // The page is hosted beside NavigationView's left rail, so its usable width
    // is noticeably smaller than the window width. Keep the documented 1000 px
    // desktop layout side-by-side and switch only once the page reaches 900 px.
    double CompactBreakpoint = 900)
{
    public double ClampGridItemSize(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinimumGridItemSize, MaximumGridItemSize) : DefaultGridItemSize;

    public double ClampTrackIconSize(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinimumTrackIconSize, MaximumTrackIconSize) : DefaultTrackIconSize;

    public double ClampCornerRadius(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinimumCornerRadius, MaximumCornerRadius) : DefaultCornerRadius;

    public static string GetEmptyAlphabetMessageKey(int tabIndex) => tabIndex switch
    {
        1 => "Lib_NoAlbumsForLetterFormat",
        2 => "Lib_NoArtistsForLetterFormat",
        _ => "Lib_NoSongsForLetterFormat"
    };

    public static string GetAlphabetGroupName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "#";
        }

        string normalized = value.TrimStart().Normalize(
            System.Text.NormalizationForm.FormD);
        foreach (char character in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(character)
                == System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            return char.IsLetter(character)
                ? char.ToUpperInvariant(character).ToString()
                : "#";
        }

        return "#";
    }

    public LibraryPageLayout CalculateLayout(double availableWidth, bool isPlaylistVisible)
    {
        availableWidth = double.IsFinite(availableWidth) ? Math.Max(0, availableWidth) : 0;
        bool isCompact = availableWidth < CompactBreakpoint;
        bool showPlaylistExclusively = isCompact && isPlaylistVisible;
        double pageMargin = availableWidth switch
        {
            < 760 => 12,
            < 1200 => 18,
            < 1700 => 24,
            _ => 28
        };
        double contentWidth = Math.Max(0, availableWidth - (pageMargin * 2));

        return new LibraryPageLayout(
            IsCompact: isCompact,
            IsPlaylistVisible: isPlaylistVisible,
            ShowPlaylistExclusively: showPlaylistExclusively,
            ShowAlphabetIndex: !isCompact,
            PlaylistWidth: showPlaylistExclusively
                ? contentWidth
                : !isCompact && isPlaylistVisible
                    ? Math.Min(contentWidth, availableWidth < 1200 ? 260 : 300)
                : 0,
            MainContentColumnSpan: isCompact ? 3 : isPlaylistVisible ? 1 : 2,
            PageMargin: pageMargin);
    }
}

public sealed record LibraryPageLayout(
    bool IsCompact,
    bool IsPlaylistVisible,
    bool ShowPlaylistExclusively,
    bool ShowAlphabetIndex,
    double PlaylistWidth,
    int MainContentColumnSpan,
    double PageMargin);
