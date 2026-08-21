using System.Windows;
using System.Windows.Media.Animation;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Animation Helper

/// <summary>
/// Provides utility methods to apply the user-configured frame rate (30, 60, 120, 180, 240, or Unlimited)
/// to WPF Timelines, Storyboards, and Animations, avoiding hardcoded 60 FPS locks.
/// </summary>
public static class AnimationHelper
{
    #region Effective Target FPS Resolution

    /// <summary>
    /// Gets the effective target FPS configured in user settings (default 60 FPS standard).
    /// Returns 0 if Unlimited.
    /// </summary>
    public static int GetEffectiveTargetFps()
    {
        if (Application.Current is App app && app.SettingsService is { } settingsService)
        {
            return settingsService.Current.EffectiveTargetFps;
        }

        return 60; // 60 FPS standard default
    }

    #endregion

    #region Frame Rate Application

    /// <summary>
    /// Applies the user's configured Target FPS to the given <see cref="Timeline"/> or <see cref="Storyboard"/>.
    /// If Unlimited (0), sets null to allow WPF to render at native display refresh rate.
    /// </summary>
    public static void ApplyDesiredFrameRate(
        Timeline timeline)
    {
        int targetFps = GetEffectiveTargetFps();

        Timeline.SetDesiredFrameRate(
            timeline,
            targetFps > 0 ? targetFps : null);
    }

    /// <summary>
    /// Applies a specific FPS to the given <see cref="Timeline"/> or <see cref="Storyboard"/>.
    /// </summary>
    public static void ApplyDesiredFrameRate(
        Timeline timeline,
        int targetFps)
    {
        Timeline.SetDesiredFrameRate(
            timeline,
            targetFps > 0 ? targetFps : null);
    }

    #endregion
}

#endregion
