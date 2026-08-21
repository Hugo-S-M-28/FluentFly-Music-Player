using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using System.Collections.Generic;

namespace FluentFlyoutWPF.Contracts;

#region Monitor Service Contract

public interface IMonitorService
{
    #region Enumeration Operations

    IReadOnlyList<MonitorOption> GetMonitorOptions();
    IReadOnlyList<MonitorUtil.MonitorInfo> GetMonitors();

    #endregion

    #region Query Operations

    MonitorUtil.MonitorInfo GetSelectedMonitor(int index) =>
        MonitorUtil.GetSelectedMonitor(index);

    MonitorUtil.MonitorInfo GetMonitorWithFocusedWindow() =>
        MonitorUtil.GetMonitorWithFocusedWindow();

    MonitorUtil.MonitorInfo GetMonitorWithCursor() =>
        MonitorUtil.GetMonitorWithCursor();

    #endregion
}

#endregion
