using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.Behaviors;
using System.ComponentModel;
using MicaWPF.Core.Enums;
using MicaWPF.Core.Helpers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace FluentFlyoutWPF.Views.Controls;

/// <summary>
/// Interaction logic for TaskbarVisualizerControl.xaml
/// </summary>
public partial class TaskbarVisualizerControl : UserControl
{
    public static readonly DependencyProperty BackdropImageProperty =
        DependencyProperty.Register(
            nameof(BackdropImage),
            typeof(ImageSource),
            typeof(TaskbarVisualizerControl),
            new PropertyMetadata(null, OnBackdropImageChanged));

    public ImageSource? BackdropImage
    {
        get => (ImageSource?)GetValue(BackdropImageProperty);
        set => SetValue(BackdropImageProperty, value);
    }

    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(TaskbarVisualizerControlViewModel),
            typeof(TaskbarVisualizerControl),
            new PropertyMetadata(null));

    public TaskbarVisualizerControlViewModel ViewModel
    {
        get => (TaskbarVisualizerControlViewModel?)GetValue(ViewModelProperty)
            ?? throw new InvalidOperationException("TaskbarVisualizerControl requires an injected ViewModel.");
        set => SetValue(ViewModelProperty, value);
    }

    public TaskbarVisualizerControl()
    {
        InitializeComponent();

        // for hover animation
        if (MainBorder.Background is not SolidColorBrush)
        {
            MainBorder.Background = new SolidColorBrush(Colors.Transparent);
            MainBorder.Background.Opacity = 0;
        }

        Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));

        if (!DesignerProperties.GetIsInDesignMode(this))
        {
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

    }

    private static void OnBackdropImageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TaskbarVisualizerControl control)
        {
            control.ViewModel.UpdateBackground(e.NewValue as ImageSource);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Activate();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Deactivate();
    }

    private void Grid_MouseEnter(object sender, MouseEventArgs e)
    {
        if (!ViewModel.IsClickable || !ViewModel.HasContent) return;
        TaskbarHoverAnimator.Apply(MainBorder, TopBorder, isPointerOver: true, animated: true);
    }

    private void Grid_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!ViewModel.IsClickable || !ViewModel.HasContent) return;
        TaskbarHoverAnimator.Apply(MainBorder, TopBorder, isPointerOver: false, animated: true);
    }

    private void Grid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // only continue when the visualizer is clickable and actually has content
        // otherwise it would show an empty container to click on which is weird
        if (ViewModel.OpenSettingsCommand.CanExecute(null))
        {
            ViewModel.OpenSettingsCommand.Execute(null);
        }
    }

    public void UpdateBackground(ImageSource? image)
    {
        if (Dispatcher.CheckAccess())
        {
            SetFallbackBackdropImage(image);
            return;
        }

        _ = Dispatcher.InvokeAsync(() =>
        {
            SetFallbackBackdropImage(image);
        });
    }

    private void SetFallbackBackdropImage(ImageSource? image)
    {
        if (BindingOperations.GetBindingExpression(this, BackdropImageProperty) == null)
        {
            BackdropImage = image;
        }

        ViewModel.UpdateBackground(image);
    }

}
