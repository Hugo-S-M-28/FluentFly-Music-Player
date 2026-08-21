using System;

namespace FluentFlyoutWPF.Contracts;

#region Localization Change Listener

public interface ILocalizationChangeListener
{
    #region Callback Operations

    void OnLocalizationChanged();

    #endregion
}

#endregion

#region Localization Change Service Contract

/// <summary>
/// Projects global localization notifications through weak, disposable subscriptions.
/// </summary>
public interface ILocalizationChangeService
{
    #region Subscription Operations

    IDisposable Subscribe(
        ILocalizationChangeListener listener);

    #endregion
}

#endregion
