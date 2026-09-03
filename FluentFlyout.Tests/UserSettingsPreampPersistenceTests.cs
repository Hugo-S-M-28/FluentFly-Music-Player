// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Xml.Serialization;
using FluentFlyoutWPF.Models;
using Xunit;

namespace FluentFlyout.Tests;

public class UserSettingsPreampPersistenceTests
{
    [Fact]
    public void EqualizerPreampSettings_DefaultValues_AreCorrect()
    {
        var settings = new UserSettings();
        Assert.Equal(1, settings.EqualizerPreampMode); // 1 = Manual
        Assert.Equal(0.0f, settings.EqualizerManualPreampDb);
    }

    [Fact]
    public void EqualizerPreampSettings_SerializesAndDeserializes_Correctly()
    {
        var settings = new UserSettings
        {
            EqualizerPreampMode = 0, // Auto
            EqualizerManualPreampDb = 4.5f
        };

        string xml = Serialize(settings);
        Assert.Contains("<EqualizerPreampMode>0</EqualizerPreampMode>", xml);
        Assert.Contains("<EqualizerManualPreampDb>4.5</EqualizerManualPreampDb>", xml);

        var restored = Deserialize(xml);
        Assert.Equal(0, restored.EqualizerPreampMode);
        Assert.Equal(4.5f, restored.EqualizerManualPreampDb);
    }

    private static string Serialize(UserSettings settings)
    {
        var serializer = new XmlSerializer(typeof(UserSettings));
        using var writer = new StringWriter();
        serializer.Serialize(writer, settings);
        return writer.ToString();
    }

    private static UserSettings Deserialize(string xml)
    {
        var serializer = new XmlSerializer(typeof(UserSettings));
        using var reader = new StringReader(xml);
        return (UserSettings)serializer.Deserialize(reader)!;
    }
}
