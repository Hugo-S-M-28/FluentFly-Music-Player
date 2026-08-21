using FluentFlyoutWPF.Helpers.Utils;
using MicaWPF.Controls;

namespace FluentFlyoutWPF.Contracts;

#region Flyout Animation Service Contract

public interface IFlyoutAnimationService
{
    #region Duration Metrics

    int GetDuration();

    #endregion

    #region Window Animation Operations

    void Open(
        MicaWindow window,
        bool alwaysBottom = false,
        MonitorUtil.MonitorInfo? monitor = null);

    void Close(
        MicaWindow window,
        bool alwaysBottom = false,
        MonitorUtil.MonitorInfo? monitor = null);

    #endregion
}

#endregion
