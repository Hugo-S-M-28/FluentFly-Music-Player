using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.Classes.Behaviors;
using MicaWPF.Core.Enums;
using MicaWPF.Core.Helpers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace FluentFlyout.Controls;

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
            new PropertyMetadata(null, OnViewModelChanged));

    private TaskbarVisualizerControlViewModel? _activeViewModel;

    public TaskbarVisualizerControlViewModel? ViewModel
    {
        get => (TaskbarVisualizerControlViewModel?)GetValue(ViewModelProperty);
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

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;

    }

    private static void OnBackdropImageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TaskbarVisualizerControl control)
        {
            control.ViewModel?.UpdateBackground(e.NewValue as ImageSource);
        }
    }

    private static void OnViewModelChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is TaskbarVisualizerControl control && control.IsLoaded)
        {
            control.ActivateViewModel(
                e.NewValue as TaskbarVisualizerControlViewModel);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ActivateViewModel(ViewModel);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        DeactivateViewModel();
    }

    private void ActivateViewModel(TaskbarVisualizerControlViewModel? viewModel)
    {
        if (ReferenceEquals(_activeViewModel, viewModel))
        {
            return;
        }

        DeactivateViewModel();
        _activeViewModel = viewModel;
        if (viewModel is null)
        {
            return;
        }

        viewModel.UpdateBackground(BackdropImage);
        viewModel.Activate();
    }

    private void DeactivateViewModel()
    {
        _activeViewModel?.Deactivate();
        _activeViewModel = null;
    }

    private void Grid_MouseEnter(object sender, MouseEventArgs e)
    {
        if (ViewModel is not { IsClickable: true, HasContent: true }) return;
        TaskbarHoverAnimator.Apply(MainBorder, TopBorder, isPointerOver: true, animated: true);
    }

    private void Grid_MouseLeave(object sender, MouseEventArgs e)
    {
        if (ViewModel is not { IsClickable: true, HasContent: true }) return;
        TaskbarHoverAnimator.Apply(MainBorder, TopBorder, isPointerOver: false, animated: true);
    }

    private void Grid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // only continue when the visualizer is clickable and actually has content
        // otherwise it would show an empty container to click on which is weird
        if (ViewModel is { } viewModel &&
            viewModel.OpenSettingsCommand.CanExecute(null))
        {
            viewModel.OpenSettingsCommand.Execute(null);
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

        ViewModel?.UpdateBackground(image);
    }

}
