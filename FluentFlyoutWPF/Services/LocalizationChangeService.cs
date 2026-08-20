using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Contracts;
using System.Threading;

namespace FluentFlyoutWPF.Services;

public sealed class LocalizationChangeService : ILocalizationChangeService
{
    public IDisposable Subscribe(ILocalizationChangeListener listener)
    {
        ArgumentNullException.ThrowIfNull(listener);

        var weakListener = new WeakReference<ILocalizationChangeListener>(listener);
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

    private sealed class Subscription(EventHandler eventHandler) : IDisposable
    {
        private EventHandler? _eventHandler = eventHandler;

        public void Dispose()
        {
            EventHandler? handler = Interlocked.Exchange(ref _eventHandler, null);
            if (handler != null)
            {
                LocalizationManager.LocalizationChanged -= handler;
            }
        }
    }
}
