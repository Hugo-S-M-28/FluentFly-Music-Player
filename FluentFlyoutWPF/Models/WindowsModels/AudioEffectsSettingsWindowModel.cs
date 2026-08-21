using System;

namespace FluentFlyoutWPF.Models.WindowsModels;

#region Audio Effects Settings Window Model

public sealed record AudioEffectsSettingsWindowModel(
    bool IsEnabled = true,
    float MinGain = -12.0f,
    float MaxGain = 12.0f)
{
    #region Gain Normalization & Formatting

    public float NormalizeGain(float gain)
    {
        if (float.IsNaN(gain))
        {
            return 0f;
        }

        float clamped = Math.Clamp(gain, MinGain, MaxGain);
        return MathF.Round(clamped * 2f, MidpointRounding.AwayFromZero) / 2f;
    }

    public string FormatGain(double value)
    {
        if (Math.Abs(value) < 0.05)
        {
            return "0";
        }

        string sign = value > 0 ? "+" : string.Empty;
        return $"{sign}{value:0.#}";
    }

    #endregion
}

#endregion
