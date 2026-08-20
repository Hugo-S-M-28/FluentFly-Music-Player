namespace FluentFlyoutWPF.Contracts;

public interface IAsyncTaskRunner
{
    void Run(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken,
        string operationName);
}
