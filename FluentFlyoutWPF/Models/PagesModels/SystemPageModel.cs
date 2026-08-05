namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record SystemPageModel(
    int DefaultVolumeStep = 2,
    int DefaultFlyoutTimeoutMs = 2500,
    int MinimumAcrylicBlurOpacity = 0,
    int MaximumAcrylicBlurOpacity = 255,
    double MinimumLibraryGridItemSize = 100,
    double MaximumLibraryGridItemSize = 250,
    double MinimumLibraryTrackIconSize = 32,
    double MaximumLibraryTrackIconSize = 96,
    double MinimumLibraryCornerRadius = 0,
    double MaximumLibraryCornerRadius = 32)
{
    public uint ClampAcrylicBlurOpacity(uint value) =>
        (uint)Math.Clamp((long)value, MinimumAcrylicBlurOpacity, MaximumAcrylicBlurOpacity);
}
