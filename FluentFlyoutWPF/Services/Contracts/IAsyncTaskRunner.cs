using System;
using System.Threading;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Contracts;

#region Async Task Runner Contract

public interface IAsyncTaskRunner
{
    #region Task Execution Operations

    void Run(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken,
        string operationName);

    #endregion
}

#endregion
