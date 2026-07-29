// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows;
using System.Windows.Controls;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;

namespace FluentFlyoutWPF.Pages;

public partial class ExternalHomePage : Page
{
    public ExternalHomePageViewModel ViewModel { get; }

    public ExternalHomePage(ExternalHomePageViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = ViewModel;
    }

    private void ExternalHomePage_Loaded(object sender, RoutedEventArgs e) =>
        ViewModel.UpdateLayout(ActualWidth, ActualHeight);

    private void ExternalHomePage_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ViewModel.UpdateLayout(e.NewSize.Width, e.NewSize.Height);
}
