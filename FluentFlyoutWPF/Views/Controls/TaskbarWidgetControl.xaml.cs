using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.Behaviors;

namespace FluentFlyoutWPF.Views.Controls;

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

    public TaskbarWidgetControlViewModel ViewModel =>
        DataContext as TaskbarWidgetControlViewModel
        ?? throw new InvalidOperationException("TaskbarWidgetControl requires an injected DataContext.");

    private TaskbarWidgetControlViewModel? CurrentViewModel =>
        DataContext as TaskbarWidgetControlViewModel;

    public TaskbarWidgetControl()
    {
        InitializeComponent();

        // for hover animation
        if (MainBorder.Background is not SolidColorBrush)
        {
            MainBorder.Background = new SolidColorBrush(Colors.Transparent);
            MainBorder.Background.Opacity = 0;
        }

        Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));

        Loaded += OnControlLoaded;
        DataContextChanged += OnControlDataContextChanged;
    }

    private void OnControlLoaded(object sender, RoutedEventArgs e)
    {
        _ = ViewModel;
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

    private static void OnBackdropImageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TaskbarWidgetControl control)
        {
            if (control.CurrentViewModel is { } viewModel)
            {
                viewModel.BackdropImage = e.NewValue as ImageSource;
            }
        }
    }

    private void Grid_MouseEnter(object sender, MouseEventArgs e)
    {
        if (string.IsNullOrEmpty(SongTitle.Text + SongArtist.Text)) return;
        TaskbarHoverAnimator.Apply(
            MainBorder,
            TopBorder,
            isPointerOver: true,
            animated: ViewModel.TaskbarWidgetAnimated);
    }

    private void Grid_MouseLeave(object sender, MouseEventArgs e)
    {
        if (string.IsNullOrEmpty(SongTitle.Text + SongArtist.Text)) return;
        TaskbarHoverAnimator.Apply(
            MainBorder,
            TopBorder,
            isPointerOver: false,
            animated: ViewModel.TaskbarWidgetAnimated);
    }

    private void Grid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {

        if (ViewModel.OpenFlyoutCommand.CanExecute(null))
        {
            ViewModel.OpenFlyoutCommand.Execute(null);
        }
    }

    public (double logicalWidth, double logicalHeight) CalculateSize(double dpiScale)
    {
        var size = ViewModel.CalculateWidgetSize();
        SongTitle.Width = size.AvailableTextWidth;
        SongArtist.Width = size.AvailableTextWidth;
        return (size.LogicalWidth, size.LogicalHeight);
    }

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
            FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(opacityAnimation1);
            FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(translateAnimation1);
            SongInfoStackPanel.BeginAnimation(OpacityProperty, opacityAnimation1);
            TranslateTransform translateTransform1 = new();
            SongInfoStackPanel.RenderTransform = translateTransform1;
            translateTransform1.BeginAnimation(TranslateTransform.XProperty, translateAnimation1);

            // don't play ControlsStackPanel animation if it's not enabled
            if (!ViewModel.TaskbarWidgetControlsEnabled)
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

            FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(opacityAnimation2);
            FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(translateAnimation2);
            ControlsStackPanel.BeginAnimation(OpacityProperty, opacityAnimation2);
            TranslateTransform translateTransform2 = new();
            ControlsStackPanel.RenderTransform = translateTransform2;
            translateTransform2.BeginAnimation(TranslateTransform.XProperty, translateAnimation2);
        }
        catch
        {
            SongInfoStackPanel.BeginAnimation(OpacityProperty, null);
            ControlsStackPanel.BeginAnimation(OpacityProperty, null);
        }
    }

}
