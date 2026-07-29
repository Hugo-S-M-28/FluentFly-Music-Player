using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using MicaWPF.Controls;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media.Animation;

namespace FluentFlyoutWPF.Windows;

/// <summary>
/// Interaction logic for LockWindow.xaml
/// </summary>
public partial class LockWindow : MicaWindow
{
    public LockWindowViewModel ViewModel { get; }

    public LockWindow(LockWindowViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = ViewModel;
        WindowHelper.SetNoActivate(this);
        InitializeComponent();
        WindowHelper.SetTopmost(this);
        CustomWindowChrome.CaptionHeight = 0;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Top = -9999; // start off-screen
        Left = SystemParameters.WorkArea.Width / 2 - Width / 2;
        Loaded += LockWindow_Loaded;
        Unloaded += LockWindow_Unloaded;
    }

    private void LockWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
        ViewModel.PropertyChanged += ViewModelOnPropertyChanged;
        ApplyVisualState(ViewModel.VisualState);
    }

    private void LockWindow_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
        StopVisualAnimations();
    }

    private void ViewModelOnPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LockWindowViewModel.VisualState))
        {
            ApplyVisualState(ViewModel.VisualState);
        }
    }

    private void ApplyVisualState(LockWindowVisualState state)
    {
        void Apply()
        {
            int msDuration = (int)(state.AnimationDuration / 1.5);

            if (state.UseAnimation)
            {
                // animate indicator opacity
                var opacityAnim = new DoubleAnimation
                {
                    To = state.IndicatorOpacity,
                    Duration = TimeSpan.FromMilliseconds(msDuration),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                LockIndicatorRectangle.BeginAnimation(OpacityProperty, opacityAnim);

                // animate indicator width
                var widthAnim = new DoubleAnimation
                {
                    To = state.IndicatorWidth,
                    Duration = TimeSpan.FromMilliseconds(msDuration),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                LockIndicatorRectangle.BeginAnimation(WidthProperty, widthAnim);

                // animate shackle rotation (open/close)
                var rotationAnim = new DoubleAnimation
                {
                    To = state.ShackleAngle,
                    Duration = TimeSpan.FromMilliseconds(msDuration),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                ShackleRotation.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, rotationAnim);

                // animate shackle bounce
                var bounceAnim = new DoubleAnimationUsingKeyFrames
                {
                    Duration = TimeSpan.FromMilliseconds(msDuration)
                };
                bounceAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(0.1),
                    new CubicEase { EasingMode = EasingMode.EaseOut }));
                bounceAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1.0),
                    new CubicEase { EasingMode = EasingMode.EaseInOut }));
                ShackleBounce.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, bounceAnim);

            }
            else
            {
                StopVisualAnimations();
                LockIndicatorRectangle.Opacity = state.IndicatorOpacity;
                LockIndicatorRectangle.Width = state.IndicatorWidth;
                ShackleRotation.Angle = state.ShackleAngle;
                ShackleBounce.Y = 0;
            }
        }

        if (Dispatcher.CheckAccess())
        {
            Apply();
        }
        else
        {
            _ = Dispatcher.InvokeAsync(Apply);
        }
    }

    private void StopVisualAnimations()
    {
        LockIndicatorRectangle.BeginAnimation(OpacityProperty, null);
        LockIndicatorRectangle.BeginAnimation(WidthProperty, null);
        ShackleRotation.BeginAnimation(
            System.Windows.Media.RotateTransform.AngleProperty,
            null);
        ShackleBounce.BeginAnimation(
            System.Windows.Media.TranslateTransform.YProperty,
            null);
    }
}
