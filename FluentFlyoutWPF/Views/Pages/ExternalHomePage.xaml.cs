// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Views.Pages;

#region External Home Page View

public partial class ExternalHomePage : Page
{
    #region View Model Accessor

    public ExternalHomePageViewModel ViewModel { get; }

    #endregion

    #region Constructor

    public ExternalHomePage(
        ExternalHomePageViewModel viewModel,
        IAudioSpectrumSource spectrumSource,
        IAlchemyFrameScheduler frameScheduler)
    {
        ViewModel = viewModel;
        InitializeComponent();
        MediaBackdropBehavior.SetSpectrumSource(BackgroundBlurImage, spectrumSource);
        MediaBackdropBehavior.SetFrameScheduler(BackgroundBlurImage, frameScheduler);
        DataContext = ViewModel;
    }

    #endregion

    #region Page Lifecycle & Layout Updates

    private void Page_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        ViewModel.OnActivated();
        ViewModel.UpdateLayout(ActualWidth, ActualHeight);
    }

    private void Page_Unloaded(
        object sender,
        RoutedEventArgs e) =>
        ViewModel.OnDeactivated();

    private void Page_SizeChanged(
        object sender,
        SizeChangedEventArgs e) =>
        ViewModel.UpdateLayout(e.NewSize.Width, e.NewSize.Height);

    #endregion
}

#endregion
