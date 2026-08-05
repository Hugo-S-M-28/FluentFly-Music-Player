namespace FluentFlyoutWPF.Contracts;

/// <summary>
/// Schedules cancelable work without exposing a WPF dispatcher or timer to a ViewModel.
/// </summary>
public interface IUiScheduler
{
    IDisposable Schedule(TimeSpan delay, Action callback);
    IDisposable SchedulePeriodic(TimeSpan interval, Action callback);
}
