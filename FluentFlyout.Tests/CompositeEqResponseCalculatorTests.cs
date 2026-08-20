using System;
using FluentFlyoutWPF.Services.Audio;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class CompositeEqResponseCalculatorTests
{
    [Fact]
    public void FlatEq_ProducesZeroMaxGainAndZeroAutoPreamp()
    {
        var bands = new EqBandConfig[]
        {
            new(31, 1.0f, EqBandConfig.DefaultQ, 0f),
            new(63, 1.0f, EqBandConfig.DefaultQ, 0f),
            new(125, 1.0f, EqBandConfig.DefaultQ, 0f),
            new(250, 1.0f, EqBandConfig.DefaultQ, 0f),
            new(500, 1.0f, EqBandConfig.DefaultQ, 0f),
            new(1000, 1.0f, EqBandConfig.DefaultQ, 0f),
            new(2000, 1.0f, EqBandConfig.DefaultQ, 0f),
            new(4000, 1.0f, EqBandConfig.DefaultQ, 0f),
            new(8000, 1.0f, EqBandConfig.DefaultQ, 0f),
            new(16000, 1.0f, EqBandConfig.DefaultQ, 0f),
        };

        float maxGainDb = CompositeEqResponseCalculator.CalculateMaxGainDb(bands);
        float autoPreampDb = CompositeEqResponseCalculator.CalculateAutoPreampDb(bands);

        Assert.InRange(maxGainDb, 0.0f, 0.01f);
        Assert.Equal(0.0f, autoPreampDb);
    }

    [Fact]
    public void SingleBandBoost_ProducesAccurateMaxGainAndHeadroom()
    {
        var bands = new EqBandConfig[]
        {
            new(1000, 1.0f, EqBandConfig.DefaultQ, 6.0f)
        };

        float maxGainDb = CompositeEqResponseCalculator.CalculateMaxGainDb(bands);
        float autoPreampDb = CompositeEqResponseCalculator.CalculateAutoPreampDb(bands, safetyMarginDb: 1.0f);

        // Max gain should be close to 6.0 dB (within 0.1 dB due to frequency grid resolution)
        Assert.InRange(maxGainDb, 5.9f, 6.1f);
        // Preamp should be -6.0 - 1.0 = -7.0 dB
        Assert.InRange(autoPreampDb, -7.1f, -6.9f);
    }

    [Fact]
    public void AdjacentBandBoosts_AccuratelyCalculateCompoundedPeak()
    {
        var bands = new EqBandConfig[]
        {
            new(31, 1.0f, EqBandConfig.DefaultQ, 6.0f),
            new(63, 1.0f, EqBandConfig.DefaultQ, 5.0f),
            new(125, 1.0f, EqBandConfig.DefaultQ, 4.0f),
            new(250, 1.0f, EqBandConfig.DefaultQ, 2.0f),
            new(500, 1.0f, EqBandConfig.DefaultQ, 1.0f),
            new(1000, 1.0f, EqBandConfig.DefaultQ, 0.0f),
            new(2000, 1.0f, EqBandConfig.DefaultQ, 0.0f),
            new(4000, 1.0f, EqBandConfig.DefaultQ, 0.0f),
            new(8000, 1.0f, EqBandConfig.DefaultQ, 0.0f),
            new(16000, 1.0f, EqBandConfig.DefaultQ, 0.0f),
        };

        float maxGainDb = CompositeEqResponseCalculator.CalculateMaxGainDb(bands);
        float autoPreampDb = CompositeEqResponseCalculator.CalculateAutoPreampDb(bands, safetyMarginDb: 1.0f);

        // Compounded peak should be greater than the single max (+6 dB) due to filter overlap
        Assert.True(maxGainDb > 6.0f, $"Expected maxGainDb > 6.0 dB, got {maxGainDb}");
        Assert.True(autoPreampDb < -7.0f, $"Expected autoPreampDb < -7.0 dB, got {autoPreampDb}");
    }

    [Fact]
    public void FrequencyResponseCurve_PopulatesCorrectly()
    {
        var bands = new EqBandConfig[]
        {
            new(1000, 1.0f, EqBandConfig.DefaultQ, 6.0f)
        };

        float[] freqs = [100f, 500f, 1000f, 2000f, 10000f];
        float[] gains = new float[freqs.Length];

        CompositeEqResponseCalculator.CalculateFrequencyResponseCurve(bands, freqs, gains);

        // At 1000 Hz, gain should be ~6 dB
        Assert.InRange(gains[2], 5.8f, 6.2f);
        // At 100 Hz, gain should be much smaller (< 1 dB)
        Assert.True(gains[0] < 1.0f);
        // At 10000 Hz, gain should be much smaller (< 1 dB)
        Assert.True(gains[4] < 1.0f);
    }
}
