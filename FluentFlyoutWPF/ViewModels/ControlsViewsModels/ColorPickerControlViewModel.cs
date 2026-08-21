using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using System.Windows;
using System.Windows.Media;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

public partial class ColorPickerControlViewModel : ObservableObject
{
    #region Color State Fields, Margin Coordinates & Constructor

    private readonly IMessenger _messenger;
    private bool _isSynchronizing;
    private double _hue;
    private double _saturation;
    private double _value = 1;
    private double _alpha = 255;
    private string _localColorHex = "#808080";
    private string _originalColorHex = "#808080";
    private double _saturationValueWidth;
    private double _saturationValueHeight;
    private double _hueHeight;
    private double _alphaHeight;

    public event EventHandler<string>? ConfirmRequested;
    public event EventHandler? CancelRequested;
    public event EventHandler? ThemeRefreshRequested;

    private Thickness _saturationValueThumbMargin = new(-8, -8, 0, 0);
    private Thickness _hueThumbMargin = new(0, -4, 0, 0);
    private Thickness _alphaThumbMargin = new(0, -4, 0, 0);

    public Thickness SaturationValueThumbMargin
    {
        get => _saturationValueThumbMargin;
        private set => SetProperty(ref _saturationValueThumbMargin, value);
    }

    public Thickness HueThumbMargin
    {
        get => _hueThumbMargin;
        private set => SetProperty(ref _hueThumbMargin, value);
    }

    public Thickness AlphaThumbMargin
    {
        get => _alphaThumbMargin;
        private set => SetProperty(ref _alphaThumbMargin, value);
    }

    public bool IsDraggingSaturationValue { get; private set; }
    public bool IsDraggingHue { get; private set; }
    public bool IsDraggingAlpha { get; private set; }

    public ColorPickerControlModel ControlModel { get; }

    public ColorPickerControlViewModel(IMessenger messenger, ColorPickerControlModel model)
    {
        _messenger = messenger;
        ControlModel = model;
        Load(ControlModel.ToHex());
    }

    #endregion

    #region Control Activation & Messenger Subscriptions

    public void Activate()
    {
        _messenger.Unregister<ThemeChangedMessage>(this);
        _messenger.Register<ThemeChangedMessage>(this, static (recipient, _) =>
        {
            var viewModel = (ColorPickerControlViewModel)recipient;
            viewModel.ThemeRefreshRequested?.Invoke(viewModel, EventArgs.Empty);
        });
    }

    public void Deactivate()
    {
        _messenger.Unregister<ThemeChangedMessage>(this);
    }

    public string LocalColorHex
    {
        get => _localColorHex;
        set
        {
            if (SetProperty(ref _localColorHex, value))
            {
                ApplyHex(value);
            }
        }
    }

    public double Hue
    {
        get => _hue;
        set
        {
            if (SetProperty(ref _hue, ColorPickerControlModel.ClampHue(value)))
            {
                StateChanged();
            }
        }
    }

    public double Saturation
    {
        get => _saturation;
        set
        {
            if (SetProperty(ref _saturation, ColorPickerControlModel.ClampUnit(value)))
            {
                StateChanged();
            }
        }
    }

    public double Value
    {
        get => _value;
        set
        {
            if (SetProperty(ref _value, ColorPickerControlModel.ClampUnit(value)))
            {
                StateChanged();
            }
        }
    }

    public double Alpha
    {
        get => _alpha;
        set
        {
            if (SetProperty(ref _alpha, ColorPickerControlModel.ClampAlpha(value)))
            {
                StateChanged();
            }
        }
    }

    public byte A
    {
        get => (byte)Math.Round(Alpha);
        set => Alpha = value;
    }

    public byte R
    {
        get => CurrentColor.R;
        set => SetRgb(value, CurrentColor.G, CurrentColor.B);
    }

    public byte G
    {
        get => CurrentColor.G;
        set => SetRgb(CurrentColor.R, value, CurrentColor.B);
    }

    public byte B
    {
        get => CurrentColor.B;
        set => SetRgb(CurrentColor.R, CurrentColor.G, value);
    }

    public Color CurrentColor
    {
        get
        {
            var (red, green, blue, _) = ColorPickerControlModel.HsvToRgba(
                Hue,
                Saturation,
                Value,
                A);
            return Color.FromArgb(A, red, green, blue);
        }
    }

    #endregion

    #region Observable Color Space Properties (HSV / RGB / Hex / Brushes)

    public SolidColorBrush SelectedColorBrush => CreateBrush(CurrentColor);
    public SolidColorBrush HuePreviewBrush
    {
        get
        {
            var (red, green, blue, _) = ColorPickerControlModel.HsvToRgba(Hue, 1, 1);
            return CreateBrush(Color.FromRgb(red, green, blue));
        }
    }

    public LinearGradientBrush AlphaGradientBrush
    {
        get
        {
            Color color = CurrentColor;
            return new LinearGradientBrush(
                [
                    new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 0),
                    new GradientStop(Color.FromArgb(255, color.R, color.G, color.B), 1)
                ],
                new Point(0.5, 1),
                new Point(0.5, 0));
        }
    }

    public void Load(string? colorHex)
    {
        _originalColorHex = string.IsNullOrWhiteSpace(colorHex) ? "#808080" : colorHex;
        _localColorHex = _originalColorHex;
        OnPropertyChanged(nameof(LocalColorHex));
        ApplyHex(_localColorHex);
    }

    #endregion

    #region Pointer Interaction & Slider Drag Gestures (HSV / Hue / Alpha)

    public void SetSaturationValue(double normalizedX, double normalizedY)
    {
        _isSynchronizing = true;
        (_saturation, _value) = ColorPickerControlModel.FromNormalizedSaturationValue(
            normalizedX,
            normalizedY);
        _isSynchronizing = false;
        StateChanged();
    }

    public void SetHue(double normalizedFromTop)
    {
        Hue = ColorPickerControlModel.HueFromNormalizedTop(normalizedFromTop);
    }

    public void SetAlpha(double normalizedFromTop)
    {
        Alpha = ColorPickerControlModel.AlphaFromNormalizedTop(normalizedFromTop);
    }

    public void BeginSaturationValueInteraction(double width, double height, Point point)
    {
        IsDraggingSaturationValue = true;
        UpdateSaturationValueInteraction(width, height, point);
    }

    public void BeginHueInteraction(double height, Point point)
    {
        IsDraggingHue = true;
        UpdateHueInteraction(height, point);
    }

    public void BeginAlphaInteraction(double height, Point point)
    {
        IsDraggingAlpha = true;
        UpdateAlphaInteraction(height, point);
    }

    public void UpdateSaturationValueInteraction(double width, double height, Point point)
    {
        UpdateSaturationValueBounds(width, height);
        if (width > 0 && height > 0)
        {
            SetSaturationValue(point.X / width, point.Y / height);
        }
    }

    public void UpdateHueInteraction(double height, Point point)
    {
        UpdateHueBounds(height);
        if (height > 0)
        {
            SetHue(point.Y / height);
        }
    }

    public void UpdateAlphaInteraction(double height, Point point)
    {
        UpdateAlphaBounds(height);
        if (height > 0)
        {
            SetAlpha(point.Y / height);
        }
    }

    public void UpdateSaturationValueBounds(double width, double height)
    {
        _saturationValueWidth = NormalizeExtent(width);
        _saturationValueHeight = NormalizeExtent(height);
        UpdateThumbMargins();
    }

    public void UpdateHueBounds(double height)
    {
        _hueHeight = NormalizeExtent(height);
        UpdateThumbMargins();
    }

    public void UpdateAlphaBounds(double height)
    {
        _alphaHeight = NormalizeExtent(height);
        UpdateThumbMargins();
    }

    public void EndInteraction()
    {
        IsDraggingSaturationValue = false;
        IsDraggingHue = false;
        IsDraggingAlpha = false;
    }

    #endregion

    #region Palette Swatches, Confirmation & Cancel Actions

    [RelayCommand]
    private void SelectSwatch(string? hex)
    {
        if (!string.IsNullOrWhiteSpace(hex))
        {
            LocalColorHex = hex;
        }
    }

    [RelayCommand]
    private void Confirm()
    {
        ConfirmRequested?.Invoke(this, LocalColorHex);
    }

    [RelayCommand]
    private void Cancel()
    {
        Load(_originalColorHex);
        CancelRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyHex(string? hex)
    {
        if (_isSynchronizing ||
            !ColorPickerControlModel.TryParseHex(hex, out RgbaColor parsedColor))
        {
            return;
        }

        _isSynchronizing = true;
        try
        {
            _alpha = parsedColor.A;
            (_hue, _saturation, _value) = ColorPickerControlModel.RgbToHsv(
                parsedColor.R,
                parsedColor.G,
                parsedColor.B);
            RaiseAll();
        }
        finally
        {
            _isSynchronizing = false;
        }
    }

    private void SetRgb(byte r, byte g, byte b)
    {
        _isSynchronizing = true;
        _alpha = CurrentColor.A;
        (_hue, _saturation, _value) = ColorPickerControlModel.RgbToHsv(r, g, b);
        _isSynchronizing = false;
        StateChanged();
    }

    #endregion

    #region Color Mathematical Models & Format Conversions

    private void StateChanged()
    {
        if (_isSynchronizing)
        {
            return;
        }

        _localColorHex = ColorPickerControlModel.ToHex(new RgbaColor(R, G, B, A));
        RaiseAll();
    }

    private void UpdateThumbMargins()
    {
        ColorPickerThumbLayout layout = ColorPickerControlModel.CalculateThumbLayout(
            Hue,
            Saturation,
            Value,
            Alpha,
            _saturationValueWidth,
            _saturationValueHeight,
            _hueHeight,
            _alphaHeight);
        SaturationValueThumbMargin = ToThickness(layout.SaturationValue);
        HueThumbMargin = ToThickness(layout.Hue);
        AlphaThumbMargin = ToThickness(layout.Alpha);
    }

    private void RaiseAll()
    {
        OnPropertyChanged(nameof(Hue));
        OnPropertyChanged(nameof(Saturation));
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(Alpha));
        OnPropertyChanged(nameof(A));
        OnPropertyChanged(nameof(R));
        OnPropertyChanged(nameof(G));
        OnPropertyChanged(nameof(B));
        OnPropertyChanged(nameof(LocalColorHex));
        OnPropertyChanged(nameof(CurrentColor));
        OnPropertyChanged(nameof(SelectedColorBrush));
        OnPropertyChanged(nameof(HuePreviewBrush));
        OnPropertyChanged(nameof(AlphaGradientBrush));
        UpdateThumbMargins();
    }

    private static SolidColorBrush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static double NormalizeExtent(double value) =>
        double.IsFinite(value) ? Math.Max(0, value) : 0;

    private static Thickness ToThickness(LayoutInsets insets) =>
        new(insets.Left, insets.Top, insets.Right, insets.Bottom);
    #endregion
}
