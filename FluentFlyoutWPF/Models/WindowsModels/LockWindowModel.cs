namespace FluentFlyoutWPF.Models.WindowsModels;

public sealed record LockWindowModel(
    string StatusText = "",
    bool IsOn = false)
{
    public static LockWindowVisualState CreateVisualState(
        bool isOn,
        bool useAnimation,
        int animationDuration,
        long revision) =>
        new(
            IndicatorOpacity: isOn ? 1.0 : 0.2,
            IndicatorWidth: isOn ? 60.0 : 36.0,
            ShackleAngle: isOn ? 0.0 : 25.0,
            UseAnimation: useAnimation,
            AnimationDuration: Math.Max(0, animationDuration),
            Revision: revision);
}

public readonly record struct LockWindowVisualState(
    double IndicatorOpacity,
    double IndicatorWidth,
    double ShackleAngle,
    bool UseAnimation,
    int AnimationDuration,
    long Revision)
{
    public static LockWindowVisualState Default { get; } =
        LockWindowModel.CreateVisualState(
            isOn: false,
            useAnimation: false,
            animationDuration: 0,
            revision: 0);
}
