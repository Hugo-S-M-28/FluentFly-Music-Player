using System;

namespace FluentFlyoutWPF.Models.PagesModels;

#region Taskbar Visualizer Page Model

public sealed record TaskbarVisualizerPageModel(
    bool IsEnabled = true,
    int MinimumBarCount = 1,
    int MaximumBarCount = 20,
    int MinimumCalibrationLevel = 0,
    int MaximumCalibrationLevel = 100,
    int MinimumAudioSensitivity = 1,
    int MaximumAudioSensitivity = 10,
    int MinimumAudioPeakLevel = 1,
    int MaximumAudioPeakLevel = 10)
{
    #region Value Normalization

    public int ClampBarCount(
        int value)
    {
        return Math.Clamp(
            value,
            MinimumBarCount,
            MaximumBarCount);
    }

    public int ClampAudioSensitivity(
        int value)
    {
        return Math.Clamp(
            value,
            MinimumAudioSensitivity,
            MaximumAudioSensitivity);
    }

    public int ClampAudioPeakLevel(
        int value)
    {
        return Math.Clamp(
            value,
            MinimumAudioPeakLevel,
            MaximumAudioPeakLevel);
    }

    #endregion
}

#endregion
