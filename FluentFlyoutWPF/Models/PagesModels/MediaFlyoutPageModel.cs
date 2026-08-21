using System;

namespace FluentFlyoutWPF.Models.PagesModels;

#region Media Flyout Page Model

public sealed record MediaFlyoutPageModel(
    int DefaultDuration = 3000,
    int MinDuration = 0,
    int MaxDuration = 10000,
    int MinimumAcrylicBlurOpacity = 0,
    int MaximumAcrylicBlurOpacity = 255)
{
    #region Duration Validation

    public int ValidateAndClampDuration(
        string? textInput,
        int fallbackValue)
    {
        if (int.TryParse(textInput, out int result))
        {
            return Math.Clamp(
                result,
                MinDuration,
                MaxDuration);
        }

        return Math.Clamp(
            fallbackValue,
            MinDuration,
            MaxDuration);
    }

    #endregion
}

#endregion
