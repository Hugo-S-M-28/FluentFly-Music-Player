using System;

namespace FluentFlyoutWPF.Models.WindowsModels;

#region Next Up Window Model

public sealed record NextUpWindowModel(
    string SongTitle = "",
    string SongArtist = "",
    double MinimumWidth = 280,
    double MaximumWidth = 960,
    double MinimumHeight = 50,
    double FixedContentWidth = 104)
{
    #region Layout Calculations

    public NextUpWindowLayout CalculateLayout(
        double headerWidth,
        double titleWidth,
        double artistWidth)
    {
        double textWidth =
            Math.Max(0, Math.Max(titleWidth, artistWidth));

        double width = Math.Clamp(
            Math.Max(0, headerWidth) + textWidth + FixedContentWidth,
            MinimumWidth,
            MaximumWidth);

        return new NextUpWindowLayout(
            WindowWidth: width,
            MinimumHeight: MinimumHeight,
            MaximumWidth: MaximumWidth,
            TextColumnMaxWidth:
                Math.Max(0, width - Math.Max(0, headerWidth) - FixedContentWidth));
    }

    #endregion
}

#endregion

#region Next Up Window Layout Results

public sealed record NextUpWindowLayout(
    double WindowWidth,
    double MinimumHeight,
    double MaximumWidth,
    double TextColumnMaxWidth);

#endregion
