using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace FluentFlyoutWPF.Controls;

public partial class ColorPickerControl : UserControl
{
    public static readonly DependencyProperty ViewModelProperty =
        DependencyProperty.Register(
            nameof(ViewModel),
            typeof(ColorPickerControlViewModel),
            typeof(ColorPickerControl),
            new PropertyMetadata(null, OnViewModelChanged));

    public static readonly DependencyProperty SelectedColorHexProperty =
        DependencyProperty.Register(
            nameof(SelectedColorHex),
            typeof(string),
            typeof(ColorPickerControl),
            new FrameworkPropertyMetadata(
                "#808080",
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnSelectedColorHexChanged));

    private bool _isSynchronizingDependencyProperty;
    private ColorPickerControlViewModel? _subscribedViewModel;

    public ColorPickerControl()
    {
        InitializeComponent();
        Loaded += ColorPickerControl_Loaded;
        Unloaded += ColorPickerControl_Unloaded;
        IsVisibleChanged += ColorPickerControl_IsVisibleChanged;
    }

    public ColorPickerControlViewModel? ViewModel
    {
        get => (ColorPickerControlViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public string SelectedColorHex
    {
        get => (string)GetValue(SelectedColorHexProperty);
        set => SetValue(SelectedColorHexProperty, value);
    }

    private void ColorPickerControl_Loaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(ViewModel);
    }

    private void ColorPickerControl_Unloaded(object sender, RoutedEventArgs e)
    {
        StopDraggingInteractions();
        DetachViewModel();
    }

    private void ColorPickerControl_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            ViewModel?.Load(SelectedColorHex);
        }
    }

    private static void OnViewModelChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is not ColorPickerControl control || !control.IsLoaded)
        {
            return;
        }

        control.DetachViewModel();
        control.AttachViewModel(e.NewValue as ColorPickerControlViewModel);
    }

    private static void OnSelectedColorHexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ColorPickerControl control && !control._isSynchronizingDependencyProperty)
        {
            control.ViewModel?.Load(e.NewValue as string);
        }
    }

    private void AttachViewModel(ColorPickerControlViewModel? viewModel)
    {
        if (viewModel is null || ReferenceEquals(_subscribedViewModel, viewModel))
        {
            return;
        }

        _subscribedViewModel = viewModel;
        viewModel.ConfirmRequested += ViewModelOnConfirmRequested;
        viewModel.CancelRequested += ViewModelOnCancelRequested;
        viewModel.Load(SelectedColorHex);
        viewModel.Activate();
    }

    private void DetachViewModel()
    {
        if (_subscribedViewModel is not { } viewModel)
        {
            return;
        }

        viewModel.ConfirmRequested -= ViewModelOnConfirmRequested;
        viewModel.CancelRequested -= ViewModelOnCancelRequested;
        viewModel.Deactivate();
        _subscribedViewModel = null;
    }

    private void ViewModelOnConfirmRequested(object? sender, string colorHex)
    {
        _isSynchronizingDependencyProperty = true;
        try
        {
            SelectedColorHex = colorHex;
        }
        finally
        {
            _isSynchronizingDependencyProperty = false;
        }

        TryCloseContainingPopup();
    }

    private void ViewModelOnCancelRequested(object? sender, EventArgs e)
    {
        TryCloseContainingPopup();
    }

    private void SaturationValueArea_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        SaturationValueArea.CaptureMouse();
        viewModel.BeginSaturationValueInteraction(
            SaturationValueArea.ActualWidth,
            SaturationValueArea.ActualHeight,
            e.GetPosition(SaturationValueArea));
    }

    private void SaturationValueArea_MouseMove(object sender, MouseEventArgs e)
    {
        if (ViewModel is not { } viewModel || !viewModel.IsDraggingSaturationValue)
        {
            return;
        }
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            StopDraggingInteractions();
            return;
        }
        viewModel.UpdateSaturationValueInteraction(
            SaturationValueArea.ActualWidth,
            SaturationValueArea.ActualHeight,
            e.GetPosition(SaturationValueArea));
    }

    private void HueArea_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        HueArea.CaptureMouse();
        viewModel.BeginHueInteraction(HueArea.ActualHeight, e.GetPosition(HueArea));
    }

    private void HueArea_MouseMove(object sender, MouseEventArgs e)
    {
        if (ViewModel is not { } viewModel || !viewModel.IsDraggingHue)
        {
            return;
        }
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            StopDraggingInteractions();
            return;
        }
        viewModel.UpdateHueInteraction(HueArea.ActualHeight, e.GetPosition(HueArea));
    }

    private void AlphaArea_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        AlphaArea.CaptureMouse();
        viewModel.BeginAlphaInteraction(AlphaArea.ActualHeight, e.GetPosition(AlphaArea));
    }

    private void AlphaArea_MouseMove(object sender, MouseEventArgs e)
    {
        if (ViewModel is not { } viewModel || !viewModel.IsDraggingAlpha)
        {
            return;
        }
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            StopDraggingInteractions();
            return;
        }
        viewModel.UpdateAlphaInteraction(AlphaArea.ActualHeight, e.GetPosition(AlphaArea));
    }

    private void InteractionSurface_MouseUp(object sender, MouseButtonEventArgs e) => StopDraggingInteractions();
    private void InteractionSurface_LostMouseCapture(object sender, MouseEventArgs e) => StopDraggingInteractions();

    private void SaturationValueArea_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ViewModel?.UpdateSaturationValueBounds(e.NewSize.Width, e.NewSize.Height);

    private void HueArea_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ViewModel?.UpdateHueBounds(e.NewSize.Height);

    private void AlphaArea_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ViewModel?.UpdateAlphaBounds(e.NewSize.Height);

    private void TryCloseContainingPopup()
    {
        if (Parent is Popup directPopup)
        {
            directPopup.IsOpen = false;
            return;
        }

        DependencyObject? current = this;
        while (current != null)
        {
            if (current is Popup popup)
            {
                popup.IsOpen = false;
                return;
            }
            current = VisualTreeHelper.GetParent(current);
        }
    }

    private void StopDraggingInteractions()
    {
        ViewModel?.EndInteraction();
        if (SaturationValueArea.IsMouseCaptured) SaturationValueArea.ReleaseMouseCapture();
        if (HueArea.IsMouseCaptured) HueArea.ReleaseMouseCapture();
        if (AlphaArea.IsMouseCaptured) AlphaArea.ReleaseMouseCapture();
    }
}
