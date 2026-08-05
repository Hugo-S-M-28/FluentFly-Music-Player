namespace FluentFlyoutWPF.Contracts;

public interface IViewLifecycleAware
{
    void OnActivated();
    void OnDeactivated();
    void OnClosed();
}
