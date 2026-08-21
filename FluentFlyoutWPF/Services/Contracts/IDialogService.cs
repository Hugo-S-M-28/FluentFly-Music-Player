using System.Threading.Tasks;

namespace FluentFlyoutWPF.Contracts;

#region Dialog Service Contract

public interface IDialogService
{
    #region Dialog Presentation Operations

    Task ShowErrorAsync(
        string title,
        string message);

    Task ShowMessageAsync(
        string title,
        string message);

    Task<bool> ShowConfirmAsync(
        string title,
        string message);

    #endregion
}

#endregion
