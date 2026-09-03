using System;

namespace FluentFlyoutWPF.Services.Audio;

/// <summary>
/// High-precision composite frequency response calculator for cascading parametric/peaking EQ filters.
/// Evaluates exact transfer function |H_total(f)| = |H_1(f) * H_2(f) * ... * H_n(f)|
/// across a fine logarithmic frequency grid to determine the true peak gain and auto-preamp headroom.
/// </summary>
public static class CompositeEqResponseCalculator
{
    #region Frequency Grid & Logarithmic Interpolation Constants

    private const int DefaultEvaluationPoints = 2048;
    private const float MinFrequency = 20.0f;
    private const float MaxFrequency = 20000.0f;

    #endregion

    #region Peak Gain Analysis Algorithms

    /// <summary>
    /// Calculates the maximum composite gain in dB across the audible spectrum (20 Hz - 20 kHz).
    /// </summary>
    public static float CalculateMaxGainDb(ReadOnlySpan<EqBandConfig> bands, float sampleRate = 48000.0f, int points = DefaultEvaluationPoints)
    {
        if (bands.IsEmpty || sampleRate <= 0f)
            return 0.0f;

        float nyquist = sampleRate * 0.5f;
        float maxFreq = MathF.Min(MaxFrequency, nyquist - 1.0f);
        if (maxFreq <= MinFrequency)
            return 0.0f;

        // Precompute coefficients for all active bands
        Span<BiQuadCoefficients> coeffs = stackalloc BiQuadCoefficients[bands.Length];
        int activeCount = 0;

        for (int i = 0; i < bands.Length; i++)
        {
            var b = bands[i];
            if (b.IsEnabled && Math.Abs(b.GainDb) > 0.001f && b.Frequency > 0f && b.Frequency < nyquist)
            {
                float q = b.Q > 0.001f ? b.Q : (b.Bandwidth > 0 ? 1.0f / (b.Bandwidth * 0.707f) : EqBandConfig.DefaultQ);
                coeffs[activeCount++] = BiQuadCoefficients.CreatePeakingEq(sampleRate, b.Frequency, q, b.GainDb);
            }
        }

        if (activeCount == 0)
            return 0.0f;

        ReadOnlySpan<BiQuadCoefficients> activeCoeffs = coeffs.Slice(0, activeCount);

        // Evaluate |H_total(f)|^2 logarithmically with double precision
        double logMin = Math.Log(MinFrequency);
        double logMax = Math.Log(maxFreq);
        double logStep = (logMax - logMin) / Math.Max(1, points - 1);

        double maxMagSq = 1.0;

        for (int p = 0; p < points; p++)
        {
            double freq = Math.Exp(logMin + p * logStep);
            double omega = 2.0 * Math.PI * freq / sampleRate;

            double cosW = Math.Cos(omega);
            double sinW = Math.Sin(omega);
            double cos2W = Math.Cos(2.0 * omega);
            double sin2W = Math.Sin(2.0 * omega);

            double totalMagSq = 1.0;
            for (int k = 0; k < activeCount; k++)
            {
                totalMagSq *= activeCoeffs[k].EvaluateMagnitudeSquared(cosW, sinW, cos2W, sin2W);
            }

            if (totalMagSq > maxMagSq)
            {
                maxMagSq = totalMagSq;
            }
        }

        double maxGainDb = 10.0 * Math.Log10(Math.Max(1e-18, maxMagSq));
        return (float)Math.Max(0.0, maxGainDb);
    }

    #endregion

    #region Auto-Preamp Headroom Calculation

    /// <summary>
    /// Calculates the required Auto-Preamp attenuation in dB to prevent clipping on full-scale input.
    /// targetPreampDb = min(0, -maxGainDb - safetyMarginDb)
    /// </summary>
    public static float CalculateAutoPreampDb(ReadOnlySpan<EqBandConfig> bands, float safetyMarginDb = 0.0f, float sampleRate = 48000.0f)
    {
        float maxGainDb = CalculateMaxGainDb(bands, sampleRate);
        if (maxGainDb <= 0.05f)
        {
            return 0.0f;
        }

        return MathF.Min(0.0f, -maxGainDb - safetyMarginDb);
    }

    #endregion

    #region Frequency Response Curve Interpolation

    /// <summary>
    /// Generates composite frequency response data for plotting the EQ curve in UI.
    /// </summary>
    public static void CalculateFrequencyResponseCurve(
        ReadOnlySpan<EqBandConfig> bands,
        Span<float> targetFrequencies,
        Span<float> outputGainsDb,
        float sampleRate = 48000.0f)
    {
        int count = Math.Min(targetFrequencies.Length, outputGainsDb.Length);
        if (count == 0) return;

        float nyquist = sampleRate * 0.5f;

        Span<BiQuadCoefficients> coeffs = stackalloc BiQuadCoefficients[bands.Length];
        int activeCount = 0;

        for (int i = 0; i < bands.Length; i++)
        {
            var b = bands[i];
            if (b.IsEnabled && Math.Abs(b.GainDb) > 0.001f && b.Frequency > 0f && b.Frequency < nyquist)
            {
                float q = b.Q > 0.001f ? b.Q : (b.Bandwidth > 0 ? 1.0f / (b.Bandwidth * 0.707f) : EqBandConfig.DefaultQ);
                coeffs[activeCount++] = BiQuadCoefficients.CreatePeakingEq(sampleRate, b.Frequency, q, b.GainDb);
            }
        }

        ReadOnlySpan<BiQuadCoefficients> activeCoeffs = coeffs.Slice(0, activeCount);

        for (int i = 0; i < count; i++)
        {
            float freq = targetFrequencies[i];
            if (freq <= 0f || freq >= nyquist)
            {
                outputGainsDb[i] = 0.0f;
                continue;
            }

            double omega = 2.0 * Math.PI * freq / sampleRate;
            double cosW = Math.Cos(omega);
            double sinW = Math.Sin(omega);
            double cos2W = Math.Cos(2.0 * omega);
            double sin2W = Math.Sin(2.0 * omega);

            double totalMagSq = 1.0;
            for (int k = 0; k < activeCount; k++)
            {
                totalMagSq *= activeCoeffs[k].EvaluateMagnitudeSquared(cosW, sinW, cos2W, sin2W);
            }

            outputGainsDb[i] = (float)(10.0 * Math.Log10(Math.Max(1e-18, totalMagSq)));
        }
    }

    #endregion
}
