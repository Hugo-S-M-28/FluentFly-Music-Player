namespace FluentFlyoutWPF.Contracts;

#region View Lifecycle Aware Contract

public interface IViewLifecycleAware
{
    #region Lifecycle Operations

    void OnActivated();
    void OnDeactivated();
    void OnClosed();

    #endregion
}

#endregion
