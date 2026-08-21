using System;

namespace FluentFlyoutWPF.Models.PagesModels;

#region System Page Model

public sealed record SystemPageModel(
    int DefaultVolumeStep = 2,
    int DefaultFlyoutTimeoutMs = 2500,
    int MinimumAcrylicBlurOpacity = 0,
    int MaximumAcrylicBlurOpacity = 255,
    double MinimumLibraryGridItemSize = LibraryAppearanceRules.MinimumGridItemSize,
    double MaximumLibraryGridItemSize = LibraryAppearanceRules.MaximumGridItemSize,
    double MinimumLibraryTrackIconSize = LibraryAppearanceRules.MinimumTrackIconSize,
    double MaximumLibraryTrackIconSize = LibraryAppearanceRules.MaximumTrackIconSize,
    double MinimumLibraryCornerRadius = LibraryAppearanceRules.MinimumCornerRadius,
    double MaximumLibraryCornerRadius = LibraryAppearanceRules.MaximumCornerRadius)
{
    #region Value Normalization

    public uint ClampAcrylicBlurOpacity(
        uint value)
    {
        return (uint)Math.Clamp(
            (long)value,
            MinimumAcrylicBlurOpacity,
            MaximumAcrylicBlurOpacity);
    }

    #endregion
}

#endregion
