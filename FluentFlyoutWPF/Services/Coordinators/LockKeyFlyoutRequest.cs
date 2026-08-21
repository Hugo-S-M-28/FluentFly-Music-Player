namespace FluentFlyoutWPF.Services.Coordinators;

#region Lock Key Flyout Request Definition

public sealed record LockKeyFlyoutRequest(
    string ResourceKey,
    string FallbackText,
    bool IsOn,
    bool UsePressedText = false);

#endregion
