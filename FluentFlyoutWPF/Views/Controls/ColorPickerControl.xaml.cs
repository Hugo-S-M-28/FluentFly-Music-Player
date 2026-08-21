using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace FluentFlyoutWPF.Views.Controls;

#region Color Picker Control

public partial class ColorPickerControl : UserControl
{
    #region Dependency Properties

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
    private ColorPickerControlViewModel? _activeViewModel;

    #endregion

    #region Properties

    public string SelectedColorHex
    {
        get => (string)GetValue(SelectedColorHexProperty);
        set => SetValue(SelectedColorHexProperty, value);
    }

    #endregion

    #region Constructor

    public ColorPickerControl()
    {
        InitializeComponent();

        DataContextChanged += ColorPickerControl_DataContextChanged;
        Loaded += ColorPickerControl_Loaded;
        Unloaded += ColorPickerControl_Unloaded;
        IsVisibleChanged += ColorPickerControl_IsVisibleChanged;
    }

    #endregion

    #region Dependency Property Callbacks

    private static void OnSelectedColorHexChanged(
        DependencyObject d,
        DependencyPropertyChangedEventArgs e)
    {
        if (d is ColorPickerControl control && !control._isSynchronizingDependencyProperty)
        {
            if (control.DataContext is ColorPickerControlViewModel viewModel)
            {
                viewModel.Load(e.NewValue as string);
            }
        }
    }

    #endregion

    #region Control Lifecycle & ViewModel Activation

    private void ColorPickerControl_DataContextChanged(
        object sender,
        DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ColorPickerControlViewModel oldViewModel)
        {
            oldViewModel.ConfirmRequested -= ViewModelOnConfirmRequested;
            oldViewModel.CancelRequested -= ViewModelOnCancelRequested;

            if (ReferenceEquals(_activeViewModel, oldViewModel))
            {
                oldViewModel.EndInteraction();
                oldViewModel.Deactivate();
                _activeViewModel = null;
            }
        }

        if (e.NewValue is ColorPickerControlViewModel newViewModel)
        {
            newViewModel.ConfirmRequested += ViewModelOnConfirmRequested;
            newViewModel.CancelRequested += ViewModelOnCancelRequested;

            if (IsLoaded)
            {
                Activate(newViewModel);
            }
        }
    }

    private void ColorPickerControl_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        if (DataContext is ColorPickerControlViewModel viewModel)
        {
            Activate(viewModel);
        }
    }

    private void ColorPickerControl_Unloaded(
        object sender,
        RoutedEventArgs e)
    {
        StopDraggingInteractions();
        _activeViewModel?.Deactivate();
        _activeViewModel = null;
    }

    private void ColorPickerControl_IsVisibleChanged(
        object sender,
        DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true && DataContext is ColorPickerControlViewModel viewModel)
        {
            viewModel.Load(SelectedColorHex);
        }
    }

    private void Activate(
        ColorPickerControlViewModel viewModel)
    {
        if (ReferenceEquals(_activeViewModel, viewModel))
        {
            return;
        }

        _activeViewModel?.Deactivate();
        viewModel.Load(SelectedColorHex);
        viewModel.Activate();
        _activeViewModel = viewModel;
    }

    #endregion

    #region Dialog & Confirmation Commands

    private void ViewModelOnConfirmRequested(
        object? sender,
        string colorHex)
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

    private void ViewModelOnCancelRequested(
        object? sender,
        EventArgs e)
    {
        TryCloseContainingPopup();
    }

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

    #endregion

    #region Mouse & Surface Interactions

    private void SaturationValueArea_MouseDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (DataContext is not ColorPickerControlViewModel viewModel)
        {
            return;
        }

        SaturationValueArea.CaptureMouse();

        viewModel.BeginSaturationValueInteraction(
            SaturationValueArea.ActualWidth,
            SaturationValueArea.ActualHeight,
            e.GetPosition(SaturationValueArea));
    }

    private void SaturationValueArea_MouseMove(
        object sender,
        MouseEventArgs e)
    {
        if (DataContext is not ColorPickerControlViewModel viewModel ||
            !viewModel.IsDraggingSaturationValue)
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

    private void HueArea_MouseDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (DataContext is not ColorPickerControlViewModel viewModel)
        {
            return;
        }

        HueArea.CaptureMouse();

        viewModel.BeginHueInteraction(
            HueArea.ActualHeight,
            e.GetPosition(HueArea));
    }

    private void HueArea_MouseMove(
        object sender,
        MouseEventArgs e)
    {
        if (DataContext is not ColorPickerControlViewModel viewModel ||
            !viewModel.IsDraggingHue)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            StopDraggingInteractions();
            return;
        }

        viewModel.UpdateHueInteraction(
            HueArea.ActualHeight,
            e.GetPosition(HueArea));
    }

    private void AlphaArea_MouseDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (DataContext is not ColorPickerControlViewModel viewModel)
        {
            return;
        }

        AlphaArea.CaptureMouse();

        viewModel.BeginAlphaInteraction(
            AlphaArea.ActualHeight,
            e.GetPosition(AlphaArea));
    }

    private void AlphaArea_MouseMove(
        object sender,
        MouseEventArgs e)
    {
        if (DataContext is not ColorPickerControlViewModel viewModel ||
            !viewModel.IsDraggingAlpha)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            StopDraggingInteractions();
            return;
        }

        viewModel.UpdateAlphaInteraction(
            AlphaArea.ActualHeight,
            e.GetPosition(AlphaArea));
    }

    private void InteractionSurface_MouseUp(
        object sender,
        MouseButtonEventArgs e) =>
        StopDraggingInteractions();

    private void InteractionSurface_LostMouseCapture(
        object sender,
        MouseEventArgs e) =>
        StopDraggingInteractions();

    private void SaturationValueArea_SizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        if (DataContext is ColorPickerControlViewModel viewModel)
        {
            viewModel.UpdateSaturationValueBounds(
                e.NewSize.Width,
                e.NewSize.Height);
        }
    }

    private void HueArea_SizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        if (DataContext is ColorPickerControlViewModel viewModel)
        {
            viewModel.UpdateHueBounds(e.NewSize.Height);
        }
    }

    private void AlphaArea_SizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        if (DataContext is ColorPickerControlViewModel viewModel)
        {
            viewModel.UpdateAlphaBounds(e.NewSize.Height);
        }
    }

    private void StopDraggingInteractions()
    {
        (DataContext as ColorPickerControlViewModel ?? _activeViewModel)?.EndInteraction();

        if (SaturationValueArea.IsMouseCaptured) SaturationValueArea.ReleaseMouseCapture();
        if (HueArea.IsMouseCaptured) HueArea.ReleaseMouseCapture();
        if (AlphaArea.IsMouseCaptured) AlphaArea.ReleaseMouseCapture();
    }

    #endregion
}

#endregion
