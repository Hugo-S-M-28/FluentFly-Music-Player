using FluentFlyoutWPF.Services;
using Xunit;

namespace FluentFlyout.Tests;

public class AsyncTaskRunnerTests
{
    [Fact]
    public async Task Run_ObservesAndCompletesOperation()
    {
        var runner = new AsyncTaskRunner();
        var completion = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        runner.Run(
            async token =>
            {
                await Task.Yield();
                token.ThrowIfCancellationRequested();
                completion.TrySetResult();
            },
            CancellationToken.None,
            "test operation");

        await completion.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Run_TreatsRequestedCancellationAsNormalCompletion()
    {
        var runner = new AsyncTaskRunner();
        using var cancellation = new CancellationTokenSource();
        var started = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        runner.Run(
            async token =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            },
            cancellation.Token,
            "cancelable test operation");

        await started.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        cancellation.Cancel();
        await Task.Delay(25, TestContext.Current.CancellationToken);
    }
}
