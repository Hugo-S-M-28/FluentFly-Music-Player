using System;

namespace FluentFlyoutWPF.Services.Audio;

#region Enums & Band Configuration Records

/// <summary>
/// Mode for preamp attenuation / gain compensation.
/// </summary>
public enum PreampMode
{
    /// <summary>
    /// Automatically calculates dynamic headroom attenuation based on the exact composite frequency response.
    /// </summary>
    Auto = 0,

    /// <summary>
    /// Uses a fixed user-selected preamp gain in dB (-12 dB to +12 dB).
    /// </summary>
    Manual = 1
}

/// <summary>
/// Immutable configuration for a single equalizer frequency band.
/// </summary>
public readonly record struct EqBandConfig(
    float Frequency,
    float Bandwidth,
    float Q,
    float GainDb,
    bool IsEnabled = true)
{
    /// <summary>
    /// Default Q for standard 1-octave spacing (approx 1.4142).
    /// </summary>
    public const float DefaultQ = 1.41421356f;
}

#endregion

#region BiQuad Filter Mathematics & Coefficients

/// <summary>
/// Normalized BiQuad filter coefficients in Direct Form II Transposed:
/// y[n] = B0 * x[n] + w1[n-1]
/// w1[n] = B1 * x[n] - A1 * y[n] + w2[n-1]
/// w2[n] = B2 * x[n] - A2 * y[n]
/// </summary>
public struct BiQuadCoefficients
{
    public float B0;
    public float B1;
    public float B2;
    public float A1;
    public float A2;

    public static readonly BiQuadCoefficients Identity = new()
    {
        B0 = 1.0f,
        B1 = 0.0f,
        B2 = 0.0f,
        A1 = 0.0f,
        A2 = 0.0f
    };

    /// <summary>
    /// Computes peaking EQ coefficients using the Audio EQ Cookbook formulas.
    /// </summary>
    public static BiQuadCoefficients CreatePeakingEq(float sampleRate, float frequency, float q, float gainDb)
    {
        if (Math.Abs(gainDb) < 0.001f || frequency <= 0f || frequency >= sampleRate * 0.5f || q <= 0.001f)
        {
            return Identity;
        }

        float w0 = 2.0f * MathF.PI * frequency / sampleRate;
        float cosW0 = MathF.Cos(w0);
        float sinW0 = MathF.Sin(w0);
        float alpha = sinW0 / (2.0f * q);
        float a = MathF.Pow(10.0f, gainDb / 40.0f); // sqrt(10^(gainDb/20))

        float b0 = 1.0f + alpha * a;
        float b1 = -2.0f * cosW0;
        float b2 = 1.0f - alpha * a;
        float a0 = 1.0f + alpha / a;
        float a1 = -2.0f * cosW0;
        float a2 = 1.0f - alpha / a;

        float invA0 = 1.0f / a0;
        return new BiQuadCoefficients
        {
            B0 = b0 * invA0,
            B1 = b1 * invA0,
            B2 = b2 * invA0,
            A1 = a1 * invA0,
            A2 = a2 * invA0
        };
    }

    /// <summary>
    /// Evaluates the squared magnitude response |H(e^jω)|^2 at a normalized angular frequency omega in [0, pi].
    /// </summary>
    public readonly float EvaluateMagnitudeSquared(float cosW, float sinW, float cos2W, float sin2W)
    {
        // Num = (B0 + B1*cosW + B2*cos2W) + j*(-B1*sinW - B2*sin2W)
        float numReal = B0 + B1 * cosW + B2 * cos2W;
        float numImag = -(B1 * sinW + B2 * sin2W);

        // Den = (1.0 + A1*cosW + A2*cos2W) + j*(-A1*sinW - A2*sin2W)
        float denReal = 1.0f + A1 * cosW + A2 * cos2W;
        float denImag = -(A1 * sinW + A2 * sin2W);

        float numMagSq = numReal * numReal + numImag * numImag;
        float denMagSq = denReal * denReal + denImag * denImag;

        return denMagSq > 1e-12f ? numMagSq / denMagSq : 1.0f;
    }
}

#endregion

#region BiQuad Channel Transformation State

/// <summary>
/// Internal state for a single BiQuad filter channel (Direct Form II Transposed).
/// </summary>
public struct BiQuadChannelState
{
    public float W1;
    public float W2;

    public void Reset()
    {
        W1 = 0f;
        W2 = 0f;
    }

    public float Transform(float sample, in BiQuadCoefficients c)
    {
        float y = c.B0 * sample + W1;
        W1 = c.B1 * sample - c.A1 * y + W2;
        W2 = c.B2 * sample - c.A2 * y;
        return y;
    }
}

#endregion

#region Audio Pipeline Configuration Snapshot

/// <summary>
/// Immutable snapshot of the entire audio pipeline configuration.
/// Safe to pass atomically between UI/Service and Audio threads.
/// </summary>
public sealed record AudioPipelineConfig
{
    public PreampMode PreampMode { get; init; } = PreampMode.Manual;
    public float ManualPreampDb { get; init; } = 0.0f;
    public float AutoPreampDb { get; init; } = 0.0f;
    public float SafetyMarginDb { get; init; } = 0.0f;
    public float OutputGainDb { get; init; } = 0.0f;
    public bool EqualizerEnabled { get; init; } = true;
    public bool LimiterEnabled { get; init; } = true;
    public float LimiterCeilingDb { get; init; } = -0.1f;
    public float PlaybackSpeed { get; init; } = 1.0f;
    public float PitchSemitones { get; init; } = 0.0f;
    public EqBandConfig[] Bands { get; init; } = Array.Empty<EqBandConfig>();

    /// <summary>
    /// Computes the effective linear preamp multiplier to apply to audio input.
    /// </summary>
    public float EffectivePreampLinear => PreampMode switch
    {
        PreampMode.Auto => MathF.Pow(10.0f, AutoPreampDb / 20.0f),
        PreampMode.Manual => MathF.Pow(10.0f, ManualPreampDb / 20.0f),
        _ => 1.0f
    };
}

#endregion
