using System.Collections.Generic;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Services;
using NAudio.Dsp;
using Xunit;

namespace FluentFlyout.Tests;

public class AudioSpectrumServiceTests
{
    [Fact]
    public void VisualizerMagnitudeCache_ComputesOnlyRequestedFrequencyBins()
    {
        Complex[] fft =
        [
            new() { X = 3, Y = 4 },
            new() { X = 5, Y = 12 },
            new() { X = 8, Y = 15 },
            new() { X = 7, Y = 24 },
            new(),
            new()
        ];
        float[] magnitudes = [-1, -1, -1];

        Visualizer.PopulateMagnitudes(fft, magnitudes, requestedCount: 2);

        Assert.Equal([5, 13, -1], magnitudes);
    }

    [Fact]
    public void Publish_ClampsBandsAndEmitsTheCurrentFrame()
    {
        var service = new AudioSpectrumService();
        AudioSpectrumFrame? emitted = null;
        service.SpectrumUpdated += frame => emitted = frame;

        service.Publish(-0.25f, 0.45f, 1.25f);

        AudioSpectrumFrame current = service.Current;
        Assert.Equal(0f, current.Bass);
        Assert.Equal(0.45f, current.Mid);
        Assert.Equal(1f, current.Treble);
        Assert.True(current.Sequence > 0);
        Assert.True(current.TimestampUtcTicks > 0);
        Assert.Equal(current, emitted);
    }

    [Fact]
    public void AcquireClient_NotifiesOnlyOnFirstAcquireAndLastRelease()
    {
        var service = new AudioSpectrumService();
        var activity = new List<bool>();
        service.ClientActivityChanged += activity.Add;

        using IDisposable first = service.AcquireClient();
        IDisposable second = service.AcquireClient();

        Assert.True(service.HasClients);
        Assert.Equal([true], activity);

        second.Dispose();
        second.Dispose();
        first.Dispose();

        Assert.False(service.HasClients);
        Assert.Equal([true, false], activity);
    }
}
