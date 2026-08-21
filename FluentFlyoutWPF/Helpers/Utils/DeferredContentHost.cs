// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Deferred Content Host

/// <summary>
/// Hosts a data template only while the content is active. The content object
/// remains available, so view-model state survives while the visual tree is
/// released when the host is hidden.
/// </summary>
public sealed class DeferredContentHost : Decorator
{
    #region Dependency Properties

    public static readonly DependencyProperty ContentProperty =
        DependencyProperty.Register(
            nameof(Content),
            typeof(object),
            typeof(DeferredContentHost),
            new FrameworkPropertyMetadata(null, OnHostPropertyChanged));

    public static readonly DependencyProperty ContentTemplateProperty =
        DependencyProperty.Register(
            nameof(ContentTemplate),
            typeof(DataTemplate),
            typeof(DeferredContentHost),
            new FrameworkPropertyMetadata(null, OnHostPropertyChanged));

    public static readonly DependencyProperty IsActiveProperty =
        DependencyProperty.Register(
            nameof(IsActive),
            typeof(bool),
            typeof(DeferredContentHost),
            new FrameworkPropertyMetadata(false, OnHostPropertyChanged));

    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    public DataTemplate? ContentTemplate
    {
        get => (DataTemplate?)GetValue(ContentTemplateProperty);
        set => SetValue(ContentTemplateProperty, value);
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    #endregion

    #region Property Changed Callbacks

    private static void OnHostPropertyChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        ((DeferredContentHost)d).RefreshChild();
    }

    #endregion

    #region Child Instantiation & Teardown

    private void RefreshChild()
    {
        if (!IsActive || Content is null)
        {
            Child = null;
            return;
        }

        if (Child is ContentPresenter presenter &&
            ReferenceEquals(presenter.Content, Content) &&
            ReferenceEquals(presenter.ContentTemplate, ContentTemplate))
        {
            return;
        }

        Child = new ContentPresenter
        {
            Content = Content,
            ContentTemplate = ContentTemplate,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
    }

    #endregion
}

#endregion
