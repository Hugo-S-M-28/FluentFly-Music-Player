// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using System;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

#region Tray Icon Control ViewModel

public partial class TrayIconControlViewModel : ObservableObject, IDisposable
{
    #region Dependencies & State

    private readonly IAppShellService _appShellService;
    private readonly ISettingsService _settingsService;
    private readonly IMessenger _messenger;
    private bool _disposed;

    public TrayIconControlModel ControlModel { get; }
    public UserSettings Settings => _settingsService.Current;

    #endregion

    #region Constructor

    public TrayIconControlViewModel(
        TrayIconControlModel controlModel,
        IAppShellService appShellService,
        ISettingsService settingsService,
        IMessenger messenger)
    {
        ControlModel = controlModel ?? throw new ArgumentNullException(nameof(controlModel));
        _appShellService = appShellService ?? throw new ArgumentNullException(nameof(appShellService));
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _messenger = messenger ?? throw new ArgumentNullException(nameof(messenger));
    }

    #endregion

    #region Menu & Interaction Commands

    [RelayCommand]
    private void OpenSettings()
    {
        _appShellService.OpenSettings();
    }

    [RelayCommand]
    private void OpenLogsFolder()
    {
        _appShellService.OpenLogsFolder();
    }

    [RelayCommand]
    private void QuitApplication()
    {
        _messenger.Send(new RequestApplicationShutdownMessage());
    }

    [RelayCommand]
    private void HandleLeftClick()
    {
        if (Settings.NIconLeftClick == 0)
        {
            _appShellService.OpenSettings();
        }
        else if (Settings.NIconLeftClick == 1)
        {
            _messenger.Send(new ShowMediaFlyoutMessage(toggleMode: false, forceShow: true));
        }
    }

    #endregion

    #region Resource Disposal

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _messenger.UnregisterAll(this);
        GC.SuppressFinalize(this);
    }

    #endregion
}

#endregion
