using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FluentFlyoutWPF.Contracts;

namespace FluentFlyoutWPF.Services;

#region WPF UI Dispatcher Implementation

public sealed class WpfUiDispatcher : IUiDispatcher
{
    private static Dispatcher Dispatcher => Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

    public void Invoke(Action action)
    {
        if (Dispatcher.CheckAccess())
            action();
        else
            Dispatcher.Invoke(action);
    }

    public Task InvokeAsync(Action action)
    {
        if (Dispatcher.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }

        return Dispatcher.InvokeAsync(action).Task;
    }
}

#endregion

#region UI Delayed & Periodic Work Scheduler

public sealed class UiScheduler(IUiDispatcher dispatcher) : IUiScheduler
{
    public IDisposable Schedule(TimeSpan delay, Action callback) =>
        new ScheduledWork(dispatcher, delay, Timeout.InfiniteTimeSpan, callback);

    public IDisposable SchedulePeriodic(TimeSpan interval, Action callback) =>
        new ScheduledWork(dispatcher, interval, interval, callback);

    private sealed class ScheduledWork : IDisposable
    {
        private readonly IUiDispatcher _dispatcher;
        private readonly Action _callback;
        private readonly bool _isPeriodic;
        private Timer? _timer;
        private int _isDisposed;

        public ScheduledWork(
            IUiDispatcher dispatcher,
            TimeSpan dueTime,
            TimeSpan period,
            Action callback)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(dueTime, TimeSpan.Zero);
            _dispatcher = dispatcher;
            _callback = callback ?? throw new ArgumentNullException(nameof(callback));
            _isPeriodic = period != Timeout.InfiniteTimeSpan;
            _timer = new Timer(OnTick, null, dueTime, period);
        }

        private void OnTick(object? state)
        {
            if (Volatile.Read(ref _isDisposed) != 0)
            {
                return;
            }

            if (!_isPeriodic)
            {
                Interlocked.Exchange(ref _timer, null)?.Dispose();
            }

            _ = _dispatcher.InvokeAsync(() =>
            {
                if (Volatile.Read(ref _isDisposed) == 0)
                {
                    _callback();
                }
            });
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
            {
                return;
            }

            Interlocked.Exchange(ref _timer, null)?.Dispose();
        }
    }
}

#endregion

#region Asynchronous Task Runner with Cancellation & Diagnostics

public sealed class AsyncTaskRunner : IAsyncTaskRunner
{
    private static readonly NLog.Logger Logger =
        NLog.LogManager.GetCurrentClassLogger();

    public void Run(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken,
        string operationName)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);
        _ = ObserveAsync(operation, cancellationToken, operationName);
    }

    private static async Task ObserveAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken,
        string operationName)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await operation(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancellation is a normal lifecycle completion.
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Asynchronous operation {0} failed.", operationName);
        }
    }
}

#endregion
