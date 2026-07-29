using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Classes.Messages;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Models.ControlsModels;
using System.Windows;
using System.Windows.Media;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

public partial class ColorPickerControlViewModel : ObservableObject, IDisposable
{
    private readonly IMessenger _messenger;
    private bool _isSynchronizing;
    private bool _isActive;
    private bool _isDisposed;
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

    public ColorPickerControlViewModel(IMessenger messenger, ColorPickerControlModel model)
    {
        _messenger = messenger;
        Load(model.ToHex());
    }

    public ColorPickerControlViewModel(IMessenger messenger)
        : this(messenger, new ColorPickerControlModel())
    {
    }

    public ColorPickerControlViewModel()
        : this(new StrongReferenceMessenger(), new ColorPickerControlModel())
    {
    }

    public void Activate()
    {
        if (_isActive || _isDisposed)
        {
            return;
        }

        _messenger.Register<ThemeChangedMessage>(this, static (recipient, _) =>
        {
            var viewModel = (ColorPickerControlViewModel)recipient;
            viewModel.ThemeRefreshRequested?.Invoke(viewModel, EventArgs.Empty);
        });
        _isActive = true;
    }

    public void Deactivate()
    {
        if (!_isActive)
        {
            return;
        }

        _messenger.Unregister<ThemeChangedMessage>(this);
        _isActive = false;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        Deactivate();
        _isDisposed = true;
        ConfirmRequested = null;
        CancelRequested = null;
        ThemeRefreshRequested = null;
        GC.SuppressFinalize(this);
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
            if (SetProperty(ref _hue, Math.Clamp(value, 0, 360)))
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
            if (SetProperty(ref _saturation, Math.Clamp(value, 0, 1)))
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
            if (SetProperty(ref _value, Math.Clamp(value, 0, 1)))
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
            if (SetProperty(ref _alpha, Math.Clamp(value, 0, 255)))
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
            Color rgb = ColorFromHsv(Hue, Saturation, Value);
            return Color.FromArgb(A, rgb.R, rgb.G, rgb.B);
        }
    }

    public SolidColorBrush SelectedColorBrush => CreateBrush(CurrentColor);
    public SolidColorBrush HuePreviewBrush => CreateBrush(ColorFromHsv(Hue, 1, 1));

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

    public void SetSaturationValue(double normalizedX, double normalizedY)
    {
        _isSynchronizing = true;
        _saturation = Math.Clamp(normalizedX, 0, 1);
        _value = 1 - Math.Clamp(normalizedY, 0, 1);
        _isSynchronizing = false;
        StateChanged();
    }

    public void SetHue(double normalizedFromTop)
    {
        Hue = (1 - Math.Clamp(normalizedFromTop, 0, 1)) * 360;
    }

    public void SetAlpha(double normalizedFromTop)
    {
        Alpha = (1 - Math.Clamp(normalizedFromTop, 0, 1)) * 255;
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
        _saturationValueWidth = Math.Max(0, width);
        _saturationValueHeight = Math.Max(0, height);
        UpdateThumbMargins();
    }

    public void UpdateHueBounds(double height)
    {
        _hueHeight = Math.Max(0, height);
        UpdateThumbMargins();
    }

    public void UpdateAlphaBounds(double height)
    {
        _alphaHeight = Math.Max(0, height);
        UpdateThumbMargins();
    }

    public void EndInteraction()
    {
        IsDraggingSaturationValue = false;
        IsDraggingHue = false;
        IsDraggingAlpha = false;
    }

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
            !AccentColorResolver.TryParseCustomAccent(hex, out var brush) ||
            brush == null)
        {
            return;
        }

        _isSynchronizing = true;
        try
        {
            Color color = brush.Color;
            _alpha = color.A;
            RgbToHsv(color, out _hue, out _saturation, out _value);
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
        RgbToHsv(Color.FromArgb((byte)Math.Round(_alpha), r, g, b), out _hue, out _saturation, out _value);
        _isSynchronizing = false;
        StateChanged();
    }

    private void StateChanged()
    {
        if (_isSynchronizing)
        {
            return;
        }

        _localColorHex = A == 255
            ? $"#{R:X2}{G:X2}{B:X2}"
            : $"#{A:X2}{R:X2}{G:X2}{B:X2}";
        RaiseAll();
    }

    private void UpdateThumbMargins()
    {
        SaturationValueThumbMargin = new Thickness(
            (Saturation * _saturationValueWidth) - 8,
            ((1 - Value) * _saturationValueHeight) - 8,
            0,
            0);
        HueThumbMargin = new Thickness(
            0,
            ((1 - (Hue / 360d)) * _hueHeight) - 4,
            0,
            0);
        AlphaThumbMargin = new Thickness(
            0,
            ((1 - (Alpha / 255d)) * _alphaHeight) - 4,
            0,
            0);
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

    public static Color ColorFromHsv(double hue, double saturation, double value)
    {
        hue %= 360;
        if (hue < 0)
        {
            hue += 360;
        }

        double chroma = value * saturation;
        double x = chroma * (1 - Math.Abs((hue / 60d % 2) - 1));
        double m = value - chroma;
        (double r, double g, double b) = hue switch
        {
            >= 0 and < 60 => (chroma, x, 0d),
            >= 60 and < 120 => (x, chroma, 0d),
            >= 120 and < 180 => (0d, chroma, x),
            >= 180 and < 240 => (0d, x, chroma),
            >= 240 and < 300 => (x, 0d, chroma),
            _ => (chroma, 0d, x)
        };

        return Color.FromRgb(
            (byte)Math.Round((r + m) * 255),
            (byte)Math.Round((g + m) * 255),
            (byte)Math.Round((b + m) * 255));
    }

    public static void RgbToHsv(Color color, out double hue, out double saturation, out double value)
    {
        double r = color.R / 255d;
        double g = color.G / 255d;
        double b = color.B / 255d;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        hue = delta <= 1e-5
            ? 0
            : max == r
                ? 60 * (((g - b) / delta) % 6)
                : max == g
                    ? 60 * (((b - r) / delta) + 2)
                    : 60 * (((r - g) / delta) + 4);
        if (hue < 0)
        {
            hue += 360;
        }

        value = max;
        saturation = max <= 0 ? 0 : delta / max;
    }
}
