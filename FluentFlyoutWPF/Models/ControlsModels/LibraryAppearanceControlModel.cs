using FluentFlyoutWPF.Models.PagesModels;
using System;

namespace FluentFlyoutWPF.Models.ControlsModels;

#region Library Appearance Control Model

public sealed class LibraryAppearanceControlModel
{
    #region Rule Limits & Steps

    public double MinimumGridItemSize =>
        LibraryAppearanceRules.MinimumGridItemSize;

    public double MaximumGridItemSize =>
        LibraryAppearanceRules.MaximumGridItemSize;

    public double GridItemSizeStep =>
        LibraryAppearanceRules.GridItemSizeStep;

    public double MinimumTrackIconSize =>
        LibraryAppearanceRules.MinimumTrackIconSize;

    public double MaximumTrackIconSize =>
        LibraryAppearanceRules.MaximumTrackIconSize;

    public double TrackIconSizeStep =>
        LibraryAppearanceRules.TrackIconSizeStep;

    public double MinimumCornerRadius =>
        LibraryAppearanceRules.MinimumCornerRadius;

    public double MaximumCornerRadius =>
        LibraryAppearanceRules.MaximumCornerRadius;

    public double CornerRadiusStep =>
        LibraryAppearanceRules.CornerRadiusStep;

    #endregion

    #region Normalization & Modification Checks

    public double ClampGridItemSize(double size) =>
        LibraryAppearanceRules.NormalizeGridItemSize(size);

    public double ClampTrackIconSize(double size) =>
        LibraryAppearanceRules.NormalizeTrackIconSize(size);

    public double ClampCornerRadius(double radius) =>
        LibraryAppearanceRules.NormalizeCornerRadius(radius);

    public bool IsModified(
        double gridItemSize,
        double trackIconSize,
        double cornerRadius)
    {
        return Math.Abs(gridItemSize - LibraryAppearanceRules.DefaultGridItemSize) > 0.1 ||
               Math.Abs(trackIconSize - LibraryAppearanceRules.DefaultTrackIconSize) > 0.1 ||
               Math.Abs(cornerRadius - LibraryAppearanceRules.DefaultCornerRadius) > 0.1;
    }

    #endregion
}

#endregion
