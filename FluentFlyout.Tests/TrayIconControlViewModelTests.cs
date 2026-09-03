// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using Xunit;

namespace FluentFlyout.Tests;

public class TrayIconControlViewModelTests
{
    [Fact]
    public void OpenSettingsCommand_CallsAppShellServiceOpenSettings()
    {
        var appShell = new FakeAppShell();
        var vm = CreateViewModel(appShell: appShell);

        vm.OpenSettingsCommand.Execute(null);

        Assert.Equal(1, appShell.OpenSettingsCalls);
    }

    [Fact]
    public void OpenLogsFolderCommand_CallsAppShellServiceOpenLogsFolder()
    {
        var appShell = new FakeAppShell();
        var vm = CreateViewModel(appShell: appShell);

        vm.OpenLogsFolderCommand.Execute(null);

        Assert.Equal(1, appShell.OpenLogsCalls);
    }

    [Fact]
    public void QuitApplicationCommand_SendsRequestApplicationShutdownMessage()
    {
        var messenger = new StrongReferenceMessenger();
        bool messageReceived = false;
        messenger.Register<RequestApplicationShutdownMessage>(this, (_, _) => messageReceived = true);

        var vm = CreateViewModel(messenger: messenger);
        vm.QuitApplicationCommand.Execute(null);

        Assert.True(messageReceived);
    }

    [Fact]
    public void HandleLeftClickCommand_OpensSettingsWhenSettingIsZero()
    {
        var settings = new UserSettings { NIconLeftClick = 0 };
        var appShell = new FakeAppShell();
        var vm = CreateViewModel(settings: settings, appShell: appShell);

        vm.HandleLeftClickCommand.Execute(null);

        Assert.Equal(1, appShell.OpenSettingsCalls);
    }

    [Fact]
    public void HandleLeftClickCommand_SendsShowMediaFlyoutMessageWhenSettingIsOne()
    {
        var settings = new UserSettings { NIconLeftClick = 1 };
        var messenger = new StrongReferenceMessenger();
        ShowMediaFlyoutMessage? receivedMessage = null;
        messenger.Register<ShowMediaFlyoutMessage>(this, (_, msg) => receivedMessage = msg);

        var vm = CreateViewModel(settings: settings, messenger: messenger);
        vm.HandleLeftClickCommand.Execute(null);

        Assert.NotNull(receivedMessage);
        Assert.False(receivedMessage.ToggleMode);
        Assert.True(receivedMessage.ForceShow);
    }

    private static TrayIconControlViewModel CreateViewModel(
        UserSettings? settings = null,
        FakeAppShell? appShell = null,
        IMessenger? messenger = null)
    {
        return new TrayIconControlViewModel(
            new TrayIconControlModel(),
            appShell ?? new FakeAppShell(),
            new FakeSettings(settings ?? new UserSettings()),
            messenger ?? new StrongReferenceMessenger());
    }

    private sealed class FakeSettings(UserSettings userSettings) : ISettingsService
    {
        public UserSettings Current { get; } = userSettings;
        public void Save() { }
    }

    private sealed class FakeAppShell : IAppShellService
    {
        public int OpenSettingsCalls { get; private set; }
        public int OpenLogsCalls { get; private set; }

        public void OpenSettings() => OpenSettingsCalls++;
        public void OpenLogsFolder() => OpenLogsCalls++;
        public void SetStartupBehavior(bool enable) { }
        public void RestartApplication() { }
    }
}
