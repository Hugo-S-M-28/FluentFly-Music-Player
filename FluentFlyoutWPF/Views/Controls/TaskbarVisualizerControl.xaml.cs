using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;

namespace FluentFlyoutWPF.Views.Controls;

/// <summary>
/// Interaction logic for TaskbarVisualizerControl.xaml
/// </summary>
public partial class TaskbarVisualizerControl : UserControl
{
    #region Dependency Properties

    public static readonly DependencyProperty BackdropImageProperty =
        DependencyProperty.Register(
            nameof(BackdropImage),
            typeof(ImageSource),
            typeof(TaskbarVisualizerControl),
            new PropertyMetadata(null, OnBackdropImageChanged));

    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(TaskbarVisualizerControlViewModel),
            typeof(TaskbarVisualizerControl),
            new PropertyMetadata(null));

    #endregion

    #region Properties

    public ImageSource? BackdropImage
    {
        get => (ImageSource?)GetValue(BackdropImageProperty);
        set => SetValue(BackdropImageProperty, value);
    }

    public TaskbarVisualizerControlViewModel ViewModel
    {
        get =>
            (TaskbarVisualizerControlViewModel?)GetValue(ViewModelProperty)
            ?? (DesignerProperties.GetIsInDesignMode(this)
                ? null!
                : throw new InvalidOperationException(
                    "TaskbarVisualizerControl requires an injected ViewModel."));

        set => SetValue(ViewModelProperty, value);
    }

    #endregion

    #region Constructor

    public TaskbarVisualizerControl()
    {
        InitializeComponent();

        InitializeBackground();
        RegisterLifecycleEvents();
    }

    #endregion

    #region Initialization

    private void InitializeBackground()
    {
        if (MainBorder.Background is not SolidColorBrush)
        {
            MainBorder.Background = new SolidColorBrush(Colors.Transparent)
            {
                Opacity = 0
            };
        }

        // Makes the control receive mouse events even when visually transparent.
        Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
    }

    private void RegisterLifecycleEvents()
    {
        if (DesignerProperties.GetIsInDesignMode(this))
            return;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    #endregion

    #region Dependency Property Callbacks

    private static void OnBackdropImageChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is not TaskbarVisualizerControl control)
            return;

        if (control.ViewModel is null)
            return;

        control.ViewModel.UpdateBackground(e.NewValue as ImageSource);
    }

    #endregion

    #region Lifecycle

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Activate();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Deactivate();
    }

    #endregion

    #region Mouse Interaction

    private void Grid_MouseEnter(object sender, MouseEventArgs e)
    {
        if (!CanInteract())
            return;

        TaskbarHoverAnimator.Apply(
            MainBorder,
            TopBorder,
            isPointerOver: true,
            animated: true);
    }

    private void Grid_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!CanInteract())
            return;

        TaskbarHoverAnimator.Apply(
            MainBorder,
            TopBorder,
            isPointerOver: false,
            animated: true);
    }

    private void Grid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!ViewModel.OpenSettingsCommand.CanExecute(null))
            return;

        ViewModel.OpenSettingsCommand.Execute(null);
    }

    private bool CanInteract()
    {
        return ViewModel.IsClickable && ViewModel.HasContent;
    }

    #endregion

    #region Background

    public void UpdateBackground(ImageSource? image)
    {
        if (Dispatcher.CheckAccess())
        {
            ApplyBackground(image);
            return;
        }

        _ = Dispatcher.InvokeAsync(() => ApplyBackground(image));
    }

    private void ApplyBackground(ImageSource? image)
    {
        if (BindingOperations.GetBindingExpression(
                this,
                BackdropImageProperty) is null)
        {
            BackdropImage = image;
        }

        ViewModel.UpdateBackground(image);
    }

    #endregion
}
