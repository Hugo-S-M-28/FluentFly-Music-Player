// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Xml.Serialization;
using FluentFlyoutWPF.Models;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class GaplessPlaybackSettingsTests
{
    [Fact]
    public void GaplessPlaybackEnabled_DefaultsToTrue()
    {
        var settings = new UserSettings();
        Assert.True(settings.GaplessPlaybackEnabled);
    }

    [Fact]
    public void GaplessPlaybackEnabled_PropertyChange_RaisesNotification()
    {
        var settings = new UserSettings();
        string? changedProperty = null;
        settings.PropertyChanged += (s, e) => changedProperty = e.PropertyName;

        settings.GaplessPlaybackEnabled = false;

        Assert.False(settings.GaplessPlaybackEnabled);
        Assert.Equal(nameof(UserSettings.GaplessPlaybackEnabled), changedProperty);
    }

    [Fact]
    public void GaplessPlaybackEnabled_SerializesAndDeserializesCorrectly()
    {
        var original = new UserSettings
        {
            GaplessPlaybackEnabled = false
        };

        var serializer = new XmlSerializer(typeof(UserSettings));
        using var writer = new StringWriter();
        serializer.Serialize(writer, original);

        string xml = writer.ToString();
        Assert.Contains("<GaplessPlaybackEnabled>false</GaplessPlaybackEnabled>", xml);

        using var reader = new StringReader(xml);
        var deserialized = (UserSettings)serializer.Deserialize(reader)!;

        Assert.False(deserialized.GaplessPlaybackEnabled);
    }
}
