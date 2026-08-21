namespace FluentFlyoutWPF.Models.WindowsModels;

#region Lock Window Model

public sealed record LockWindowModel(
    string StatusText = "",
    bool IsOn = false)
{
    #region Visual State Calculation

    public LockWindowVisualState CalculateVisualState(
        bool isOn,
        bool isBoldUi)
    {
        return new LockWindowVisualState(
            UseMediumFontWeight: isBoldUi,
            IndicatorOpacity: isOn ? 1.0 : 0.2,
            IndicatorWidth: isOn ? 60.0 : 36.0,
            ShackleAngle: isOn ? 0.0 : 25.0);
    }

    #endregion
}

#endregion

#region Lock Window Visual State

public readonly record struct LockWindowVisualState(
    bool UseMediumFontWeight,
    double IndicatorOpacity,
    double IndicatorWidth,
    double ShackleAngle);

#endregion
