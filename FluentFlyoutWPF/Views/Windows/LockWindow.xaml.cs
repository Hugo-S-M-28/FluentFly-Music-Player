using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using MicaWPF.Controls;
using System.Windows;
using System.Windows.Media.Animation;

namespace FluentFlyoutWPF.Views.Windows;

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
    }

    public void ApplyVisualState(int animationDuration)
    {
        Dispatcher.Invoke(() =>
        {
            int msDuration = (int)(animationDuration / 1.5);

            if (ViewModel.UseAnimation)
            {
                // animate indicator opacity
                var opacityAnim = new DoubleAnimation
                {
                    To = ViewModel.IndicatorOpacity,
                    Duration = TimeSpan.FromMilliseconds(msDuration),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(opacityAnim);
                LockIndicatorRectangle.BeginAnimation(OpacityProperty, opacityAnim);

                // animate indicator width
                var widthAnim = new DoubleAnimation
                {
                    To = ViewModel.IndicatorWidth,
                    Duration = TimeSpan.FromMilliseconds(msDuration),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(widthAnim);
                LockIndicatorRectangle.BeginAnimation(WidthProperty, widthAnim);

                // animate shackle rotation (open/close)
                var rotationAnim = new DoubleAnimation
                {
                    To = ViewModel.ShackleAngle,
                    Duration = TimeSpan.FromMilliseconds(msDuration),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(rotationAnim);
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
                FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(bounceAnim);
                ShackleBounce.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, bounceAnim);

            }
            else
            {
                LockIndicatorRectangle.BeginAnimation(OpacityProperty, null);
                LockIndicatorRectangle.BeginAnimation(WidthProperty, null);
                ShackleRotation.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, null);
                ShackleBounce.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, null);

                LockIndicatorRectangle.Opacity = ViewModel.IndicatorOpacity;
                LockIndicatorRectangle.Width = ViewModel.IndicatorWidth;
                ShackleRotation.Angle = ViewModel.ShackleAngle;
                ShackleBounce.Y = 0;
            }
        });
    }
}
