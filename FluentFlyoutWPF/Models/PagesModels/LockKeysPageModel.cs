using System;

namespace FluentFlyoutWPF.Models.PagesModels;

#region Lock Keys Page Model

public sealed record LockKeysPageModel(
    int DefaultLockKeysDuration = 2000,
    int MinDuration = 0,
    int MaxDuration = 10000)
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
