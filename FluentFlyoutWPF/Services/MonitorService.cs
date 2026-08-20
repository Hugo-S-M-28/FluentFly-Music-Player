using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using System.Linq;

namespace FluentFlyoutWPF.Services;

public sealed class MonitorService : IMonitorService
{
    public IReadOnlyList<MonitorOption> GetMonitorOptions()
    {
        return MonitorUtil.GetMonitors()
            .Select((monitor, index) => new MonitorOption
            {
                Index = index,
                DeviceId = monitor.deviceId,
                IsPrimary = monitor.isPrimary,
                DisplayName = monitor.isPrimary
                    ? $"* {index + 1} ({monitor.deviceName})"
                    : $"{index + 1} ({monitor.deviceName})"
            })
            .ToList();
    }

    public IReadOnlyList<MonitorUtil.MonitorInfo> GetMonitors()
    {
        return MonitorUtil.GetMonitors();
    }

    public MonitorUtil.MonitorInfo GetSelectedMonitor(int index)
    {
        return MonitorUtil.GetSelectedMonitor(index);
    }

    public MonitorUtil.MonitorInfo GetMonitorWithFocusedWindow()
    {
        return MonitorUtil.GetMonitorWithFocusedWindow();
    }

    public MonitorUtil.MonitorInfo GetMonitorWithCursor()
    {
        return MonitorUtil.GetMonitorWithCursor();
    }
}
