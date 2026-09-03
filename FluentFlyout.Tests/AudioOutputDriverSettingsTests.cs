// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Xml.Serialization;
using FluentFlyoutWPF.Models;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class AudioOutputDriverSettingsTests
{
    [Fact]
    public void AudioOutputDriver_DefaultsToStandardWaveOut()
    {
        var settings = new UserSettings();
        Assert.Equal(0, settings.AudioOutputDriverIndex);
        Assert.Equal(AudioOutputDriverKind.StandardWaveOut, settings.AudioOutputDriver);
    }

    [Theory]
    [InlineData(0, AudioOutputDriverKind.StandardWaveOut)]
    [InlineData(1, AudioOutputDriverKind.WasapiShared)]
    [InlineData(2, AudioOutputDriverKind.WasapiExclusive)]
    public void AudioOutputDriver_IndexMapping_MatchesEnum(int index, AudioOutputDriverKind expectedKind)
    {
        var settings = new UserSettings
        {
            AudioOutputDriverIndex = index
        };

        Assert.Equal(expectedKind, settings.AudioOutputDriver);
    }

    [Fact]
    public void AudioOutputDriver_SetterThroughEnum_UpdatesIndex()
    {
        var settings = new UserSettings
        {
            AudioOutputDriver = AudioOutputDriverKind.WasapiExclusive
        };

        Assert.Equal(2, settings.AudioOutputDriverIndex);
        Assert.Equal(AudioOutputDriverKind.WasapiExclusive, settings.AudioOutputDriver);
    }

    [Fact]
    public void AudioOutputDriver_PropertyChange_RaisesNotification()
    {
        var settings = new UserSettings();
        string? changedProperty = null;
        settings.PropertyChanged += (s, e) => changedProperty = e.PropertyName;

        settings.AudioOutputDriverIndex = 2;

        Assert.Equal(2, settings.AudioOutputDriverIndex);
        Assert.Equal(nameof(UserSettings.AudioOutputDriverIndex), changedProperty);
    }

    [Fact]
    public void AudioOutputDriver_SerializesAndDeserializesCorrectly()
    {
        var original = new UserSettings
        {
            AudioOutputDriverIndex = 2
        };

        var serializer = new XmlSerializer(typeof(UserSettings));
        using var writer = new StringWriter();
        serializer.Serialize(writer, original);

        string xml = writer.ToString();
        Assert.Contains("<AudioOutputDriverIndex>2</AudioOutputDriverIndex>", xml);

        using var reader = new StringReader(xml);
        var deserialized = (UserSettings)serializer.Deserialize(reader)!;

        Assert.Equal(2, deserialized.AudioOutputDriverIndex);
        Assert.Equal(AudioOutputDriverKind.WasapiExclusive, deserialized.AudioOutputDriver);
    }
}
