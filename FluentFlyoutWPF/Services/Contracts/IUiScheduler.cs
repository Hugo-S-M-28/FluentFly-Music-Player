using System;

namespace FluentFlyoutWPF.Contracts;

#region UI Scheduler Contract

/// <summary>
/// Schedules cancelable work without exposing a WPF dispatcher or timer to a ViewModel.
/// </summary>
public interface IUiScheduler
{
    #region Scheduling Operations

    IDisposable Schedule(
        TimeSpan delay,
        Action callback);

    IDisposable SchedulePeriodic(
        TimeSpan interval,
        Action callback);

    #endregion
}

#endregion
