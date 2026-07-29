using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.Classes.Behaviors;
using System.ComponentModel;

namespace FluentFlyout.Controls;

/// <summary>
/// Interaction logic for TaskbarWidgetControl.xaml
/// </summary>
public partial class TaskbarWidgetControl : UserControl
{
    public static readonly DependencyProperty BackdropImageProperty =
        DependencyProperty.Register(
            nameof(BackdropImage),
            typeof(ImageSource),
            typeof(TaskbarWidgetControl),
            new PropertyMetadata(null, OnBackdropImageChanged));

    public ImageSource? BackdropImage
    {
        get => (ImageSource?)GetValue(BackdropImageProperty);
        set => SetValue(BackdropImageProperty, value);
    }

    private TaskbarWidgetControlViewModel? _subscribedViewModel;
    public TaskbarWidgetControlViewModel? ViewModel =>
        DataContext as TaskbarWidgetControlViewModel;

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    public TaskbarWidgetControl()
    {
        InitializeComponent();
        DataContextChanged += TaskbarWidgetControl_DataContextChanged;
        Loaded += TaskbarWidgetControl_Loaded;
        Unloaded += TaskbarWidgetControl_Unloaded;

        // for hover animation
        if (MainBorder.Background is not SolidColorBrush)
        {
            MainBorder.Background = new SolidColorBrush(Colors.Transparent);
            MainBorder.Background.Opacity = 0;
        }

        Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
    }

    private static void OnBackdropImageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TaskbarWidgetControl control)
        {
            if (control.ViewModel is { } viewModel)
            {
                viewModel.BackdropImage = e.NewValue as ImageSource;
            }
        }
    }

    private void TaskbarWidgetControl_Loaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(ViewModel);
    }

    private void TaskbarWidgetControl_Unloaded(object sender, RoutedEventArgs e)
    {
        DetachViewModel();
    }

    private void TaskbarWidgetControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        DetachViewModel();
        if (IsLoaded)
        {
            AttachViewModel(e.NewValue as TaskbarWidgetControlViewModel);
        }
    }

    private void AttachViewModel(TaskbarWidgetControlViewModel? viewModel)
    {
        if (viewModel is null || ReferenceEquals(_subscribedViewModel, viewModel))
        {
            return;
        }

        _subscribedViewModel = viewModel;
        viewModel.PropertyChanged += ViewModelOnPropertyChanged;
        viewModel.BackdropImage = BackdropImage;
        viewModel.Activate();
    }

    private void DetachViewModel()
    {
        if (_subscribedViewModel is not { } viewModel)
        {
            return;
        }

        viewModel.PropertyChanged -= ViewModelOnPropertyChanged;
        viewModel.Deactivate();
        _subscribedViewModel = null;
    }

    private void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TaskbarWidgetControlViewModel.ProgressRatio))
        {
            Dispatcher.Invoke(UpdateProgressVisual);
        }
    }

    public void ReorderControls()
    {
        ViewModel?.RefreshControlsLayout();
    }

    private void MainBorder_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        MainBorder.Clip = new RectangleGeometry(
            new Rect(0, 0, e.NewSize.Width, e.NewSize.Height),
            6,
            6);
        UpdateProgressVisual();
    }

    private void Grid_MouseEnter(object sender, MouseEventArgs e)
    {
        if (ViewModel is not { } viewModel ||
            string.IsNullOrEmpty(SongTitle.Text + SongArtist.Text))
        {
            return;
        }

        TaskbarHoverAnimator.Apply(
            MainBorder,
            TopBorder,
            isPointerOver: true,
            animated: viewModel.TaskbarWidgetAnimated);
    }

    private void Grid_MouseLeave(object sender, MouseEventArgs e)
    {
        if (ViewModel is not { } viewModel ||
            string.IsNullOrEmpty(SongTitle.Text + SongArtist.Text))
        {
            return;
        }

        TaskbarHoverAnimator.Apply(
            MainBorder,
            TopBorder,
            isPointerOver: false,
            animated: viewModel.TaskbarWidgetAnimated);
    }

    private void Grid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {

        if (ViewModel is { } viewModel &&
            viewModel.OpenFlyoutCommand.CanExecute(null))
        {
            viewModel.OpenFlyoutCommand.Execute(null);
        }
    }

    public (double logicalWidth, double logicalHeight) CalculateSize(double dpiScale)
    {
        if (ViewModel is not { } viewModel)
        {
            return (0, 40);
        }

        var size = viewModel.CalculateWidgetSize();
        SongTitle.Width = size.AvailableTextWidth;
        SongArtist.Width = size.AvailableTextWidth;
        return (size.LogicalWidth, size.LogicalHeight);
    }

    public void ApplyPlaybackState(bool trackChanged)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        if (!viewModel.HasMedia)
        {
            // no media playing, hide UI
            Dispatcher.Invoke(() =>
            {
                if (viewModel.TaskbarWidgetHideCompletely)
                {
                    Visibility = Visibility.Collapsed;
                    return;
                }

                MainBorder.Background = new SolidColorBrush(Colors.Transparent);
                MainBorder.Background.Opacity = 0;
                TopBorder.BorderBrush = Brushes.Transparent;
                ProgressLine.Width = 0;

                Visibility = Visibility.Visible;
            });
            return;
        }

        Dispatcher.Invoke(() =>
        {
            if (trackChanged && viewModel.TaskbarWidgetAnimated)
            {
                AnimateEntrance(viewModel);
            }

            viewModel.RefreshProgressFromPlaybackSource();
            UpdateProgressVisual();
            Visibility = Visibility.Visible;
        });
    }

    private void AnimateEntrance(TaskbarWidgetControlViewModel viewModel)
    {
        try
        {
            int msDuration = viewModel.AnimationDuration;

            // opacity and left to right animation for SongInfoStackPanel
            DoubleAnimation opacityAnimation1 = new()
            {
                From = 0.0,
                To = 1.0,
                Duration = TimeSpan.FromMilliseconds(msDuration),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            DoubleAnimation translateAnimation1 = new()
            {
                From = -10,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(msDuration),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            // Apply animations to SongInfoStackPanel
            SongInfoStackPanel.BeginAnimation(OpacityProperty, opacityAnimation1);
            TranslateTransform translateTransform1 = new();
            SongInfoStackPanel.RenderTransform = translateTransform1;
            translateTransform1.BeginAnimation(TranslateTransform.XProperty, translateAnimation1);

            // don't play ControlsStackPanel animation if it's not enabled
            if (!viewModel.TaskbarWidgetControlsEnabled)
                return;

            // Separate animation instances for ControlsStackPanel
            DoubleAnimation opacityAnimation2 = new()
            {
                From = 0.0,
                To = 1.0,
                Duration = TimeSpan.FromMilliseconds(msDuration),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            DoubleAnimation translateAnimation2 = new()
            {
                From = -10,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(msDuration),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            ControlsStackPanel.BeginAnimation(OpacityProperty, opacityAnimation2);
            TranslateTransform translateTransform2 = new();
            ControlsStackPanel.RenderTransform = translateTransform2;
            translateTransform2.BeginAnimation(TranslateTransform.XProperty, translateAnimation2);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Taskbar Widget error during entrance animation");
        }
    }

    public void UpdateProgress(double currentSeconds, double totalSeconds)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        viewModel.UpdateProgress(currentSeconds, totalSeconds);
        Dispatcher.Invoke(UpdateProgressVisual);
    }

    private void UpdateProgressVisual()
    {
        double availableWidth = RootGrid.ActualWidth > 0
            ? RootGrid.ActualWidth
            : (ActualWidth > 0 ? ActualWidth : MainBorder.ActualWidth);

        if (ViewModel is not { } viewModel ||
            viewModel.ProgressRatio <= 0 ||
            availableWidth <= 0)
        {
            ProgressLine.Width = 0;
            return;
        }

        ProgressLine.Width = availableWidth * viewModel.ProgressRatio;
    }
}
