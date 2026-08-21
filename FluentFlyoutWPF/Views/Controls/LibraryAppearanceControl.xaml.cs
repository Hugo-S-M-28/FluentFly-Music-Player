using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.Views.Controls;

public partial class LibraryAppearanceControl : UserControl
{
    #region Dependency Properties

    public static readonly DependencyProperty GridItemSizeProperty =
        DependencyProperty.Register(
            nameof(GridItemSize),
            typeof(double),
            typeof(LibraryAppearanceControl),
            new FrameworkPropertyMetadata(
                LibraryAppearanceRules.DefaultGridItemSize,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty TrackIconSizeProperty =
        DependencyProperty.Register(
            nameof(TrackIconSize),
            typeof(double),
            typeof(LibraryAppearanceControl),
            new FrameworkPropertyMetadata(
                LibraryAppearanceRules.DefaultTrackIconSize,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty CornerRadiusProperty =
        DependencyProperty.Register(
            nameof(CornerRadius),
            typeof(double),
            typeof(LibraryAppearanceControl),
            new FrameworkPropertyMetadata(
                LibraryAppearanceRules.DefaultCornerRadius,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty ResetCommandProperty =
        DependencyProperty.Register(
            nameof(ResetCommand),
            typeof(ICommand),
            typeof(LibraryAppearanceControl),
            new PropertyMetadata(null));

    #endregion

    #region Construction & View Lifecycle

    public LibraryAppearanceControl()
    {
        InitializeComponent();
    }

    #endregion

    #region Appearance Properties

    public double GridItemSize
    {
        get => (double)GetValue(GridItemSizeProperty);
        set => SetValue(GridItemSizeProperty, value);
    }

    public double TrackIconSize
    {
        get => (double)GetValue(TrackIconSizeProperty);
        set => SetValue(TrackIconSizeProperty, value);
    }

    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    #endregion

    #region Commands

    public ICommand? ResetCommand
    {
        get => (ICommand?)GetValue(ResetCommandProperty);
        set => SetValue(ResetCommandProperty, value);
    }

    #endregion
}
