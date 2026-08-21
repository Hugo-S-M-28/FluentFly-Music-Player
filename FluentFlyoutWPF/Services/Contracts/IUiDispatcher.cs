using System;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Contracts;

#region UI Dispatcher Contract

public interface IUiDispatcher
{
    #region Dispatch Operations

    void Invoke(Action action);
    Task InvokeAsync(Action action);

    #endregion
}

#endregion
