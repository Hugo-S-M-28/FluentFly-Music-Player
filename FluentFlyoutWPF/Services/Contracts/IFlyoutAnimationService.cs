using FluentFlyoutWPF.Helpers.Utils;
using MicaWPF.Controls;

namespace FluentFlyoutWPF.Contracts;

public interface IFlyoutAnimationService
{
    int GetDuration();
    void Open(MicaWindow window, bool alwaysBottom = false, MonitorUtil.MonitorInfo? monitor = null);
    void Close(MicaWindow window, bool alwaysBottom = false, MonitorUtil.MonitorInfo? monitor = null);
}
