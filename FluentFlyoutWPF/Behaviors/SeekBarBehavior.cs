using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Behaviors;

public static class SeekBarBehavior
{
    #region Attached Dependency Properties & Accessors

    public static readonly DependencyProperty BeginCommandProperty =
        DependencyProperty.RegisterAttached(
            "BeginCommand",
            typeof(ICommand),
            typeof(SeekBarBehavior),
            new PropertyMetadata(null, OnCommandChanged));

    public static readonly DependencyProperty PreviewCommandProperty =
        DependencyProperty.RegisterAttached(
            "PreviewCommand",
            typeof(ICommand),
            typeof(SeekBarBehavior),
            new PropertyMetadata(null, OnCommandChanged));

    public static readonly DependencyProperty CommitCommandProperty =
        DependencyProperty.RegisterAttached(
            "CommitCommand",
            typeof(ICommand),
            typeof(SeekBarBehavior),
            new PropertyMetadata(null, OnCommandChanged));

    private static readonly DependencyProperty IsHookedProperty =
        DependencyProperty.RegisterAttached(
            "IsHooked",
            typeof(bool),
            typeof(SeekBarBehavior),
            new PropertyMetadata(false));

    private static readonly DependencyProperty IsInteractingProperty =
        DependencyProperty.RegisterAttached(
            "IsInteracting",
            typeof(bool),
            typeof(SeekBarBehavior),
            new PropertyMetadata(false));

    public static ICommand? GetBeginCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(BeginCommandProperty);

    public static void SetBeginCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(BeginCommandProperty, value);

    public static ICommand? GetPreviewCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(PreviewCommandProperty);

    public static void SetPreviewCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(PreviewCommandProperty, value);

    public static ICommand? GetCommitCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(CommitCommandProperty);

    public static void SetCommitCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(CommitCommandProperty, value);

    #endregion

    #region Slider Visual Lifecycle & Input Hooking

    private static void OnCommandChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is not Slider slider || (bool)slider.GetValue(IsHookedProperty))
        {
            return;
        }

        slider.SetValue(IsHookedProperty, true);
        slider.PreviewMouseLeftButtonDown += OnPointerDown;
        slider.PreviewMouseLeftButtonUp += OnPointerUp;
        slider.ValueChanged += OnValueChanged;
    }

    #endregion

    #region Pointer Gesture Handling & Value Seeking

    private static void OnPointerDown(object sender, MouseButtonEventArgs e)
    {
        var slider = (Slider)sender;
        if ((bool)slider.GetValue(IsInteractingProperty))
        {
            return;
        }

        Point pointer = e.GetPosition(slider);
        double thumbWidth = slider.Template.FindName("Thumb", slider) is Thumb thumb
            ? thumb.ActualWidth
            : 0;
        double target = MainWindowModel.CalculateSeekTarget(
            pointer.X,
            slider.ActualWidth,
            thumbWidth,
            slider.Maximum);

        slider.SetValue(IsInteractingProperty, true);
        Execute(GetBeginCommand(slider), null);
        Execute(GetPreviewCommand(slider), target);
    }

    private static void OnPointerUp(object sender, MouseButtonEventArgs e)
    {
        var slider = (Slider)sender;
        if (!(bool)slider.GetValue(IsInteractingProperty))
        {
            return;
        }

        slider.SetValue(IsInteractingProperty, false);
        Execute(GetCommitCommand(slider), slider.Value);
    }

    private static void OnValueChanged(
        object sender,
        RoutedPropertyChangedEventArgs<double> e)
    {
        var slider = (Slider)sender;
        if ((bool)slider.GetValue(IsInteractingProperty))
        {
            Execute(GetPreviewCommand(slider), e.NewValue);
        }
    }

    private static void Execute(ICommand? command, object? parameter)
    {
        if (command?.CanExecute(parameter) == true)
        {
            command.Execute(parameter);
        }
    }

    #endregion
}
