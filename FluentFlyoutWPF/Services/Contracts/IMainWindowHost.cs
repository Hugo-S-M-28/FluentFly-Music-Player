// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Threading.Tasks;
using System.Windows.Media;

namespace FluentFlyoutWPF.Contracts;

#region Main Window Host Contract

public interface IMainWindowHost : IDisposable
{
    #region Host Events

    event EventHandler? Loaded;
    event EventHandler? PointerEntered;
    event EventHandler? Closed;
    event EventHandler? TrayLeftClicked;

    #endregion

    #region Host State Properties

    bool IsVisible { get; }
    bool IsPointerOver { get; }
    nint Handle { get; }

    #endregion

    #region Window & Platform Operations

    void Hide();
    void SetVisible();
    void EnableBackdrop();
    void EnsureTopmost();
    void OpenAnimated();
    void CloseAnimated();
    void ApplyAccentColor(SolidColorBrush? brush, bool notifyOthers);
    void InitializePlatformHooks();
    Task RecreateTrayIconAsync(int maxAttempts = 3, int delayMs = 500);
    void Invoke(Action action);
    void InvokeAsync(Action action);
    void InvokeAsync(Func<Task> action);

    #endregion
}

#endregion
