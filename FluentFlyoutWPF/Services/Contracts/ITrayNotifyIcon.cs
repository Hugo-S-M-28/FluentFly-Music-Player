// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows;
using System.Windows.Media;

namespace FluentFlyoutWPF.Contracts;

#region Tray NotifyIcon Contract

public interface ITrayNotifyIcon
{
    bool IsRegistered { get; }
    ImageSource? Icon { get; set; }
    string TooltipText { get; set; }
    Visibility Visibility { get; set; }
    void Register();
    void Unregister();
}

#endregion
