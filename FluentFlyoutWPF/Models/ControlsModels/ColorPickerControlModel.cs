namespace FluentFlyoutWPF.Models.ControlsModels;

/// <summary>
/// Initial, serializable color state for the picker. Interactive HSV state is
/// owned by the view model; this model supplies the value to restore on load.
/// </summary>
public sealed record ColorPickerControlModel(byte R = 128, byte G = 128, byte B = 128, byte A = 255)
{
    public string ToHex() => A == byte.MaxValue
        ? $"#{R:X2}{G:X2}{B:X2}"
        : $"#{A:X2}{R:X2}{G:X2}{B:X2}";
}
