using System;

namespace FluentFlyoutWPF.Models.WindowsModels;

public sealed record EqualizerWindowModel(
    bool IsEnabled = true,
    float MinGain = -12.0f,
    float MaxGain = 12.0f)
{
    public float NormalizeGain(float gain) => Math.Clamp(gain, MinGain, MaxGain);

    public string FormatGain(double value)
    {
        if (Math.Abs(value) < 0.05)
        {
            return "0";
        }

        string sign = value > 0 ? "+" : string.Empty;
        return $"{sign}{value:0.#}";
    }
}
