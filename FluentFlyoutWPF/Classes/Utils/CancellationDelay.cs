namespace FluentFlyoutWPF.Classes.Utils;

internal static class CancellationDelay
{
    internal static async Task<bool> WaitAsync(int millisecondsDelay, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return false;

        var completion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var timer = new Timer(
            static state => ((TaskCompletionSource<bool>)state!).TrySetResult(true),
            completion,
            Math.Max(0, millisecondsDelay),
            Timeout.Infinite);
        using CancellationTokenRegistration registration = cancellationToken.Register(
            static state => ((TaskCompletionSource<bool>)state!).TrySetResult(false),
            completion);

        return await completion.Task;
    }
}
