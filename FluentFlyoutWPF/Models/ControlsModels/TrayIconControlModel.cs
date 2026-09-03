// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using CommunityToolkit.Mvvm.ComponentModel;

namespace FluentFlyoutWPF.Models.ControlsModels;

#region Tray Icon Control Model

public partial class TrayIconControlModel : ObservableObject
{
    #region Observables & State

    [ObservableProperty]
    private string tooltipText = "FluentFlyout";

    [ObservableProperty]
    private bool isRegistered;

    [ObservableProperty]
    private bool isHidden;

    [ObservableProperty]
    private int leftClickAction;

    #endregion

    #region Action Helpers

    public const int ActionOpenSettings = 0;
    public const int ActionShowMediaFlyout = 1;

    public bool ShouldOpenSettingsOnLeftClick => LeftClickAction == ActionOpenSettings;
    public bool ShouldShowMediaFlyoutOnLeftClick => LeftClickAction == ActionShowMediaFlyout;

    #endregion
}

#endregion
