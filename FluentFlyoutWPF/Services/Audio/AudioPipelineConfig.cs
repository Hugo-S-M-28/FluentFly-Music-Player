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
/// Normalized BiQuad filter coefficients in Direct Form II Transposed with full 64-bit (double) precision:
/// y[n] = B0 * x[n] + w1[n-1]
/// w1[n] = B1 * x[n] - A1 * y[n] + w2[n-1]
/// w2[n] = B2 * x[n] - A2 * y[n]
/// </summary>
public struct BiQuadCoefficients
{
    public double B0;
    public double B1;
    public double B2;
    public double A1;
    public double A2;

    public static readonly BiQuadCoefficients Identity = new()
    {
        B0 = 1.0,
        B1 = 0.0,
        B2 = 0.0,
        A1 = 0.0,
        A2 = 0.0
    };

    /// <summary>
    /// Computes peaking EQ coefficients using the Audio EQ Cookbook formulas with 64-bit double precision.
    /// </summary>
    public static BiQuadCoefficients CreatePeakingEq(float sampleRate, float frequency, float q, float gainDb)
    {
        if (Math.Abs(gainDb) < 0.001f || frequency <= 0f || frequency >= sampleRate * 0.5f || q <= 0.001f)
        {
            return Identity;
        }

        double w0 = 2.0 * Math.PI * frequency / sampleRate;
        double cosW0 = Math.Cos(w0);
        double sinW0 = Math.Sin(w0);
        double alpha = sinW0 / (2.0 * q);
        double a = Math.Pow(10.0, gainDb / 40.0); // sqrt(10^(gainDb/20))

        double b0 = 1.0 + alpha * a;
        double b1 = -2.0 * cosW0;
        double b2 = 1.0 - alpha * a;
        double a0 = 1.0 + alpha / a;
        double a1 = -2.0 * cosW0;
        double a2 = 1.0 - alpha / a;

        double invA0 = 1.0 / a0;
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
    public readonly double EvaluateMagnitudeSquared(double cosW, double sinW, double cos2W, double sin2W)
    {
        // Num = (B0 + B1*cosW + B2*cos2W) + j*(-B1*sinW - B2*sin2W)
        double numReal = B0 + B1 * cosW + B2 * cos2W;
        double numImag = -(B1 * sinW + B2 * sin2W);

        // Den = (1.0 + A1*cosW + A2*cos2W) + j*(-A1*sinW - A2*sin2W)
        double denReal = 1.0 + A1 * cosW + A2 * cos2W;
        double denImag = -(A1 * sinW + A2 * sin2W);

        double numMagSq = numReal * numReal + numImag * numImag;
        double denMagSq = denReal * denReal + denImag * denImag;

        return denMagSq > 1e-18 ? numMagSq / denMagSq : 1.0;
    }
}

#endregion

#region BiQuad Channel Transformation State

/// <summary>
/// Internal 64-bit state for a single BiQuad filter channel (Direct Form II Transposed).
/// </summary>
public struct BiQuadChannelState
{
    public double W1;
    public double W2;

    public void Reset()
    {
        W1 = 0.0;
        W2 = 0.0;
    }

    public float Transform(float sample, in BiQuadCoefficients c)
    {
        double x = sample;
        double y = c.B0 * x + W1;
        W1 = c.B1 * x - c.A1 * y + W2;
        W2 = c.B2 * x - c.A2 * y;
        return (float)y;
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
