namespace FluentFlyoutWPF.Models.WindowsModels;

public sealed record LockWindowModel(
    string StatusText = "",
    bool IsOn = false)
{
    public LockWindowVisualState CalculateVisualState(bool isOn, bool isBoldUi)
    {
        return new LockWindowVisualState(
            UseMediumFontWeight: isBoldUi,
            IndicatorOpacity: isOn ? 1.0 : 0.2,
            IndicatorWidth: isOn ? 60.0 : 36.0,
            ShackleAngle: isOn ? 0.0 : 25.0);
    }
}

public readonly record struct LockWindowVisualState(
    bool UseMediumFontWeight,
    double IndicatorOpacity,
    double IndicatorWidth,
    double ShackleAngle);
