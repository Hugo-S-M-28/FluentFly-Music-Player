namespace FluentFlyoutWPF.Helpers;

/// <summary>
/// Defines whether developer-only features are available in the current build.
/// </summary>
public static class DeveloperModePolicy
{
    public static bool IsAvailable { get; } =
#if DEBUG
        true;
#else
        false;
#endif
}
