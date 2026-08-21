using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using System.Collections.Generic;
using System.Linq;

namespace FluentFlyoutWPF.Services;

#region Monitor Service

public sealed class MonitorService : IMonitorService
{
    #region Monitor Options & Enumeration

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

    #endregion

    #region Monitor Query Operations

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

    #endregion
}

#endregion
