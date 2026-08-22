using System.Windows.Media;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using Xunit;

namespace FluentFlyout.Tests;

public class PlaybackSourceModeAccentSyncTests
{
    [Fact]
    public void SwitchToExternal_ClearsStaleAlbumArtAccentState_AndNotifiesMessenger()
    {
        var messenger = new StrongReferenceMessenger();
        var settings = new UserSettings
        {
            PlaybackSourceMode = PlaybackSourceMode.InternalPlayer,
            UseAlbumArtAsAccentColor = true
        };

        var redBrush = new SolidColorBrush(Colors.Red);
        redBrush.Freeze();
        AccentColorState.SetAlbumArtAccent(redBrush, isReliable: true);
        Assert.True(AccentColorState.HasReliableAlbumArtAccent);

        bool receivedAccentMessage = false;
        messenger.Register<UpdateAccentColorMessage>(this, (_, _) =>
        {
            receivedAccentMessage = true;
        });

        var coordinator = SettingsCoordinatorTestHarness.Create(settings, messenger);

        // Switch to External
        settings.PlaybackSourceMode = PlaybackSourceMode.ExternalMediaControl;

        Assert.False(AccentColorState.HasReliableAlbumArtAccent);
        Assert.Null(AccentColorState.AlbumArtAccentBrush);
        Assert.True(receivedAccentMessage);

        coordinator.Dispose();
    }

    [Fact]
    public void SwitchToInternal_ClearsStaleAlbumArtAccentState_AndNotifiesMessenger()
    {
        var messenger = new StrongReferenceMessenger();
        var settings = new UserSettings
        {
            PlaybackSourceMode = PlaybackSourceMode.ExternalMediaControl,
            UseAlbumArtAsAccentColor = true
        };

        var blueBrush = new SolidColorBrush(Colors.Blue);
        blueBrush.Freeze();
        AccentColorState.SetAlbumArtAccent(blueBrush, isReliable: true);
        Assert.True(AccentColorState.HasReliableAlbumArtAccent);

        bool receivedAccentMessage = false;
        messenger.Register<UpdateAccentColorMessage>(this, (_, _) =>
        {
            receivedAccentMessage = true;
        });

        var coordinator = SettingsCoordinatorTestHarness.Create(settings, messenger);

        // Switch to Internal
        settings.PlaybackSourceMode = PlaybackSourceMode.InternalPlayer;

        Assert.False(AccentColorState.HasReliableAlbumArtAccent);
        Assert.Null(AccentColorState.AlbumArtAccentBrush);
        Assert.True(receivedAccentMessage);

        coordinator.Dispose();
    }

    [Fact]
    public void AccentResolver_WhenAlbumArtCleared_FallsBackToNeutralWhenNoCustomAccent()
    {
        var settings = new UserSettings
        {
            UseAlbumArtAsAccentColor = true,
            UseCustomAccentColor = false
        };

        AccentColorState.Clear();

        var palette = AccentColorResolver.ResolvePalette(settings);

        Assert.Equal(AccentColorSource.Neutral, palette.Source);
        Assert.False(palette.IsAccentActive);
    }

    [Fact]
    public void AccentResolver_WhenAlbumArtCleared_FallsBackToCustomAccentIfConfigured()
    {
        var settings = new UserSettings
        {
            UseAlbumArtAsAccentColor = true,
            UseCustomAccentColor = true,
            CustomAccentColorHex = "#0087C3"
        };

        AccentColorState.Clear();

        var palette = AccentColorResolver.ResolvePalette(settings);

        Assert.Equal(AccentColorSource.Custom, palette.Source);
        Assert.True(palette.IsAccentActive);
        Assert.Equal(Color.FromRgb(0x00, 0x87, 0xC3), palette.AccentBrush.Color);
    }
}
