using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Contracts;

public interface IMonitorService
{
    IReadOnlyList<MonitorOption> GetMonitorOptions();
    IReadOnlyList<MonitorUtil.MonitorInfo> GetMonitors();
    MonitorUtil.MonitorInfo GetSelectedMonitor(int index) => MonitorUtil.GetSelectedMonitor(index);
    MonitorUtil.MonitorInfo GetMonitorWithFocusedWindow() => MonitorUtil.GetMonitorWithFocusedWindow();
    MonitorUtil.MonitorInfo GetMonitorWithCursor() => MonitorUtil.GetMonitorWithCursor();
}
