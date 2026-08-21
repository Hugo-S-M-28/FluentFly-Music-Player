namespace FluentFlyoutWPF.Models;

#region Monitor Option

public sealed class MonitorOption
{
    #region Properties

    public int Index { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public bool IsPrimary { get; init; }
    public string DeviceId { get; init; } = string.Empty;

    #endregion
}

#endregion
