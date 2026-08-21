namespace FluentFlyoutWPF.Helpers;

#region Developer Mode Policy

/// <summary>
/// Defines whether developer-only features are available in the current build.
/// </summary>
public static class DeveloperModePolicy
{
    #region Policy Property

    public static bool IsAvailable { get; } =
#if DEBUG
        true;
#else
        false;
#endif

    #endregion
}

#endregion
