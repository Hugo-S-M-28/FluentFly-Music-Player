// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FluentFlyoutWPF.Views.Controls;

#region Tray Icon Control View

public partial class TrayIconControl : UserControl, ITrayNotifyIcon, IDisposable
{
    #region View Model Accessor

    public TrayIconControlViewModel ViewModel { get; }

    #endregion

    #region Constructor

    public TrayIconControl(TrayIconControlViewModel viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = ViewModel;
        InitializeComponent();

#pragma warning disable CS8622 // WPF-UI Tray ships mismatched nullable delegate metadata.
        nIcon.LeftClick += OnTrayLeftClick;
#pragma warning restore CS8622
    }

    #endregion

    #region Event Handlers

    private void OnTrayLeftClick(object? sender, RoutedEventArgs e)
    {
        ViewModel.HandleLeftClickCommand.Execute(null);
    }

    #endregion

    #region ITrayNotifyIcon Implementation

    public bool IsRegistered => nIcon.IsRegistered;

    public ImageSource? Icon
    {
        get => nIcon.Icon;
        set => nIcon.Icon = value!;
    }

    public string TooltipText
    {
        get => nIcon.TooltipText;
        set => nIcon.TooltipText = value;
    }

    public void Register() => nIcon.Register();

    public void Unregister() => nIcon.Unregister();

    #endregion

    #region Resource Disposal

    public void Dispose()
    {
#pragma warning disable CS8622 // WPF-UI Tray ships mismatched nullable delegate metadata.
        nIcon.LeftClick -= OnTrayLeftClick;
#pragma warning restore CS8622
        if (nIcon.IsRegistered)
        {
            nIcon.Unregister();
        }
        ViewModel.Dispose();
        GC.SuppressFinalize(this);
    }

    #endregion
}

#endregion
