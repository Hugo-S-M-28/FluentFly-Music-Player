using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using MicaWPF.Controls;
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FluentFlyoutWPF.Views.Windows;

#region Lock Window View

/// <summary>
/// Interaction logic for LockWindow.xaml
/// </summary>
public partial class LockWindow : MicaWindow
{
    #region View Model Accessor

    public LockWindowViewModel ViewModel { get; }

    #endregion

    #region Constructor & Window Chrome Setup

    public LockWindow(
        LockWindowViewModel viewModel)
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

    #endregion

    #region Visual State & Shackle Animations

    public void ApplyVisualState(
        int animationDuration)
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
                AnimationHelper.ApplyDesiredFrameRate(opacityAnim);
                LockIndicatorRectangle.BeginAnimation(OpacityProperty, opacityAnim);

                // animate indicator width
                var widthAnim = new DoubleAnimation
                {
                    To = ViewModel.IndicatorWidth,
                    Duration = TimeSpan.FromMilliseconds(msDuration),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                AnimationHelper.ApplyDesiredFrameRate(widthAnim);
                LockIndicatorRectangle.BeginAnimation(WidthProperty, widthAnim);

                // animate shackle rotation (open/close)
                var rotationAnim = new DoubleAnimation
                {
                    To = ViewModel.ShackleAngle,
                    Duration = TimeSpan.FromMilliseconds(msDuration),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                AnimationHelper.ApplyDesiredFrameRate(rotationAnim);
                ShackleRotation.BeginAnimation(RotateTransform.AngleProperty, rotationAnim);

                // animate shackle bounce
                var bounceAnim = new DoubleAnimationUsingKeyFrames
                {
                    Duration = TimeSpan.FromMilliseconds(msDuration)
                };
                bounceAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(0.1),
                    new CubicEase { EasingMode = EasingMode.EaseOut }));
                bounceAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1.0),
                    new CubicEase { EasingMode = EasingMode.EaseInOut }));
                AnimationHelper.ApplyDesiredFrameRate(bounceAnim);
                ShackleBounce.BeginAnimation(TranslateTransform.YProperty, bounceAnim);
            }
            else
            {
                LockIndicatorRectangle.BeginAnimation(OpacityProperty, null);
                LockIndicatorRectangle.BeginAnimation(WidthProperty, null);
                ShackleRotation.BeginAnimation(RotateTransform.AngleProperty, null);
                ShackleBounce.BeginAnimation(TranslateTransform.YProperty, null);

                LockIndicatorRectangle.Opacity = ViewModel.IndicatorOpacity;
                LockIndicatorRectangle.Width = ViewModel.IndicatorWidth;
                ShackleRotation.Angle = ViewModel.ShackleAngle;
                ShackleBounce.Y = 0;
            }
        });
    }

    #endregion
}

#endregion
