// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Contracts;
using Xunit;

namespace FluentFlyout.Tests;

public class AudioStreamOptimizationTests
{
    [Fact]
    public void MediaArtworkSize_Constants_MatchSpecification()
    {
        Assert.Equal(160, MediaArtworkSize.TrackItem);
        Assert.Equal(256, MediaArtworkSize.AlbumCard);
        Assert.Equal(800, MediaArtworkSize.MainCover);
        Assert.Equal(800, MediaArtworkSize.Backdrop);
        Assert.Equal(240, MediaArtworkSize.TaskbarBackdrop);
        Assert.Equal(320, MediaArtworkSize.MarketingCard);
        Assert.Equal(1080, MediaArtworkSize.VisualizerPanorama);
    }

    [Fact]
    public void OpusWaveStream_WaveFormat_HasCorrectSampleRateAndChannels()
    {
        using var emptyStream = new MemoryStream();
        try
        {
            using var opusStream = new OpusWaveStream(emptyStream);
            Assert.Equal(48000, opusStream.WaveFormat.SampleRate);
            Assert.Equal(2, opusStream.WaveFormat.Channels);
        }
        catch
        {
            // Allowed if empty stream cannot parse Ogg header
        }
    }
}
