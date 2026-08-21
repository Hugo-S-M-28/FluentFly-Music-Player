using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using System;

namespace FluentFlyoutWPF.Models.ControlsModels;

#region Playlist Layout Rules

/// <summary>
/// Shared responsive contract for every host that presents the playback queue.
/// Keeping these values beside the control model prevents pages from assigning
/// different widths to the same PlaylistControl at the same viewport size.
/// </summary>
public static class PlaylistLayoutRules
{
    #region Constants & Breakpoints

    public const double CompactContentBreakpoint = 300;
    public const double ReducedPanelBreakpoint = 1200;
    public const double ReducedPanelWidth = 260;
    public const double WidePanelWidth = 380;

    #endregion

    #region Layout Calculations

    public static double GetDesktopPanelWidth(
        double availableWidth,
        double reducedPanelWidth = ReducedPanelWidth,
        double widePanelWidth = WidePanelWidth,
        double reducedPanelBreakpoint = ReducedPanelBreakpoint)
    {
        double normalizedWidth =
            double.IsFinite(availableWidth)
                ? Math.Max(0, availableWidth)
                : 0;

        double targetWidth =
            normalizedWidth < reducedPanelBreakpoint
                ? reducedPanelWidth
                : widePanelWidth;

        return Math.Min(
            normalizedWidth,
            Math.Max(0, targetWidth));
    }

    #endregion
}

#endregion

#region Playlist Control Model

public sealed class PlaylistControlModel
{
    #region Queue Collection

    /// <summary>
    /// Stable UI-facing mirror of the playback queue. Keeping it in the model
    /// allows the view model to reconcile queue updates without replacing the
    /// collection observed by the virtualized ListView.
    /// </summary>
    public BulkObservableCollection<TrackModel> PlaylistItems { get; } = new();

    #endregion
}

#endregion
