namespace FluentFlyoutWPF.Contracts;

public interface ILocalizationChangeListener
{
    void OnLocalizationChanged();
}

/// <summary>
/// Projects global localization notifications through weak, disposable subscriptions.
/// </summary>
public interface ILocalizationChangeService
{
    IDisposable Subscribe(ILocalizationChangeListener listener);
}
