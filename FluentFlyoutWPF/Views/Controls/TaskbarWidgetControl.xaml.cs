using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;

namespace FluentFlyoutWPF.Views.Controls;

/// <summary>
/// Interaction logic for TaskbarWidgetControl.xaml
/// </summary>
public partial class TaskbarWidgetControl : UserControl
{
    #region Dependency Properties

    public static readonly DependencyProperty BackdropImageProperty =
        DependencyProperty.Register(
            nameof(BackdropImage),
            typeof(ImageSource),
            typeof(TaskbarWidgetControl),
            new PropertyMetadata(null, OnBackdropImageChanged));

    #endregion

    #region Properties

    public ImageSource? BackdropImage
    {
        get => (ImageSource?)GetValue(BackdropImageProperty);
        set => SetValue(BackdropImageProperty, value);
    }

    public TaskbarWidgetControlViewModel ViewModel =>
        DataContext as TaskbarWidgetControlViewModel
        ?? (DesignerProperties.GetIsInDesignMode(this)
            ? null!
            : throw new InvalidOperationException(
                "TaskbarWidgetControl requires an injected DataContext."));

    private TaskbarWidgetControlViewModel? CurrentViewModel =>
        DataContext as TaskbarWidgetControlViewModel;

    #endregion

    #region Constructor

    public TaskbarWidgetControl()
    {
        InitializeComponent();

        // For hover animation.
        if (MainBorder.Background is not SolidColorBrush)
        {
            MainBorder.Background = new SolidColorBrush(Colors.Transparent);
            MainBorder.Background.Opacity = 0;
        }

        Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));

        if (!DesignerProperties.GetIsInDesignMode(this))
        {
            Loaded += OnControlLoaded;
            DataContextChanged += OnControlDataContextChanged;
        }
    }

    #endregion

    #region Control Lifecycle

    private void OnControlLoaded(object sender, RoutedEventArgs e)
    {
        if (DesignerProperties.GetIsInDesignMode(this) ||
            CurrentViewModel == null)
        {
            return;
        }

        ApplyViewModelPresentationState();
    }

    private void OnControlDataContextChanged(
        object sender,
        DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded && CurrentViewModel != null)
        {
            ApplyViewModelPresentationState();
        }
    }

    private void ApplyViewModelPresentationState()
    {
        if (CurrentViewModel is not { } viewModel)
        {
            return;
        }

        viewModel.BackdropImage = BackdropImage;
    }

    #endregion

    #region Dependency Property Callbacks

    private static void OnBackdropImageChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is TaskbarWidgetControl control)
        {
            if (control.CurrentViewModel is { } viewModel)
            {
                viewModel.BackdropImage = e.NewValue as ImageSource;
            }
        }
    }

    #endregion

    #region Mouse Interaction

    private void Grid_MouseEnter(object sender, MouseEventArgs e)
    {
        if (string.IsNullOrEmpty(SongTitle.Text + SongArtist.Text))
            return;

        TaskbarHoverAnimator.Apply(
            MainBorder,
            TopBorder,
            isPointerOver: true,
            animated: ViewModel.TaskbarWidgetAnimated);
    }

    private void Grid_MouseLeave(object sender, MouseEventArgs e)
    {
        if (string.IsNullOrEmpty(SongTitle.Text + SongArtist.Text))
            return;

        TaskbarHoverAnimator.Apply(
            MainBorder,
            TopBorder,
            isPointerOver: false,
            animated: ViewModel.TaskbarWidgetAnimated);
    }

    private void Grid_MouseLeftButtonUp(
        object sender,
        MouseButtonEventArgs e)
    {
        if (ViewModel.OpenFlyoutCommand.CanExecute(null))
        {
            ViewModel.OpenFlyoutCommand.Execute(null);
        }
    }

    #endregion

    #region Layout

    public (double logicalWidth, double logicalHeight) CalculateSize(
        double dpiScale)
    {
        var size = ViewModel.CalculateWidgetSize();

        SongTitle.Width = size.AvailableTextWidth;
        SongArtist.Width = size.AvailableTextWidth;

        return (size.LogicalWidth, size.LogicalHeight);
    }

    #endregion

    #region Entrance Animation

    public void PlayEntranceAnimation(bool trackChanged)
    {
        if (trackChanged && ViewModel.TaskbarWidgetAnimated)
        {
            AnimateEntrance();
        }
    }

    private void AnimateEntrance()
    {
        try
        {
            int msDuration = ViewModel.AnimationDuration;

            AnimateSongInfo(msDuration);

            // Don't play ControlsStackPanel animation if it's not enabled.
            if (!ViewModel.TaskbarWidgetControlsEnabled)
                return;

            AnimateControls(msDuration);
        }
        catch
        {
            SongInfoStackPanel.BeginAnimation(OpacityProperty, null);
            ControlsStackPanel.BeginAnimation(OpacityProperty, null);
        }
    }

    private void AnimateSongInfo(int msDuration)
    {
        // Opacity animation for SongInfoStackPanel.
        DoubleAnimation opacityAnimation = new()
        {
            From = 0.0,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(msDuration),
            EasingFunction = new QuadraticEase
            {
                EasingMode = EasingMode.EaseOut
            }
        };

        // Left-to-right animation for SongInfoStackPanel.
        DoubleAnimation translateAnimation = new()
        {
            From = -10,
            To = 0,
            Duration = TimeSpan.FromMilliseconds(msDuration),
            EasingFunction = new QuadraticEase
            {
                EasingMode = EasingMode.EaseOut
            }
        };

        FluentFlyoutWPF.Helpers.Utils.AnimationHelper
            .ApplyDesiredFrameRate(opacityAnimation);

        FluentFlyoutWPF.Helpers.Utils.AnimationHelper
            .ApplyDesiredFrameRate(translateAnimation);

        SongInfoStackPanel.BeginAnimation(
            OpacityProperty,
            opacityAnimation);

        TranslateTransform translateTransform = new();

        SongInfoStackPanel.RenderTransform = translateTransform;

        translateTransform.BeginAnimation(
            TranslateTransform.XProperty,
            translateAnimation);
    }

    private void AnimateControls(int msDuration)
    {
        // Opacity animation for ControlsStackPanel.
        DoubleAnimation opacityAnimation = new()
        {
            From = 0.0,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(msDuration),
            EasingFunction = new QuadraticEase
            {
                EasingMode = EasingMode.EaseOut
            }
        };

        // Left-to-right animation for ControlsStackPanel.
        DoubleAnimation translateAnimation = new()
        {
            From = -10,
            To = 0,
            Duration = TimeSpan.FromMilliseconds(msDuration),
            EasingFunction = new QuadraticEase
            {
                EasingMode = EasingMode.EaseOut
            }
        };

        FluentFlyoutWPF.Helpers.Utils.AnimationHelper
            .ApplyDesiredFrameRate(opacityAnimation);

        FluentFlyoutWPF.Helpers.Utils.AnimationHelper
            .ApplyDesiredFrameRate(translateAnimation);

        ControlsStackPanel.BeginAnimation(
            OpacityProperty,
            opacityAnimation);

        TranslateTransform translateTransform = new();

        ControlsStackPanel.RenderTransform = translateTransform;

        translateTransform.BeginAnimation(
            TranslateTransform.XProperty,
            translateAnimation);
    }

    #endregion
}
