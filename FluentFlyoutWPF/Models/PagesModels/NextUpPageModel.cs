using System;

namespace FluentFlyoutWPF.Models.PagesModels;

#region Next Up Page Model

public sealed record NextUpPageModel(
    int DefaultDisplayDurationMs = 4000,
    double PreferredWidth = 320,
    double PreferredHeight = 90)
{
    #region Duration Validation

    public int ValidateDuration(
        int durationMs)
    {
        return Math.Clamp(
            durationMs,
            0,
            10000);
    }

    public int ValidateAndClampDuration(
        string? textInput,
        int fallbackValue)
    {
        if (int.TryParse(textInput, out int result))
        {
            return ValidateDuration(result);
        }

        return ValidateDuration(fallbackValue);
    }

    #endregion
}

#endregion
