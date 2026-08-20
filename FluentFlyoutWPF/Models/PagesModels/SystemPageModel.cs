namespace FluentFlyoutWPF.Models.PagesModels;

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
    public uint ClampAcrylicBlurOpacity(uint value) =>
        (uint)Math.Clamp((long)value, MinimumAcrylicBlurOpacity, MaximumAcrylicBlurOpacity);
}
