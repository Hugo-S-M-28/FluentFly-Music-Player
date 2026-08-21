using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using System;
using System.Threading;

namespace FluentFlyoutWPF.Services;

#region Localization Change Service

public sealed class LocalizationChangeService : ILocalizationChangeService
{
    #region Subscription Management

    public IDisposable Subscribe(
        ILocalizationChangeListener listener)
    {
        ArgumentNullException.ThrowIfNull(listener);

        var weakListener =
            new WeakReference<ILocalizationChangeListener>(listener);

        EventHandler? eventHandler = null;
        eventHandler = (_, _) =>
        {
            if (weakListener.TryGetTarget(out ILocalizationChangeListener? target))
            {
                target.OnLocalizationChanged();
                return;
            }

            LocalizationManager.LocalizationChanged -= eventHandler;
        };

        LocalizationManager.LocalizationChanged += eventHandler;
        return new Subscription(eventHandler);
    }

    #endregion

    #region Subscription Token Implementation

    private sealed class Subscription(
        EventHandler eventHandler) : IDisposable
    {
        private EventHandler? _eventHandler = eventHandler;

        public void Dispose()
        {
            EventHandler? handler =
                Interlocked.Exchange(ref _eventHandler, null);

            if (handler != null)
            {
                LocalizationManager.LocalizationChanged -= handler;
            }
        }
    }

    #endregion
}

#endregion
