using System.Threading.Tasks;
using System.Windows;
using FluentFlyoutWPF.Helpers.Utils;

namespace FluentFlyoutWPF.Services;

#region Dialog Service

public class DialogService : IDialogService
{
    static DialogService()
    {
        MessageBoxCompatibilityHelper.EnsureRegistered();
    }

    #region Error Dialog Presentation

    public Task ShowErrorAsync(
        string title,
        string message)
    {
        return Application.Current.Dispatcher.Invoke(async () =>
        {
            Wpf.Ui.Controls.MessageBox messageBox = new()
            {
                Title = title,
                Content = message,
                CloseButtonText =
                    Application.Current.TryFindResource("General_Ok")?.ToString() ?? "OK"
            };

            await messageBox.ShowDialogAsync();
        });
    }

    #endregion

    #region Message Dialog Presentation

    public Task ShowMessageAsync(
        string title,
        string message)
    {
        return Application.Current.Dispatcher.Invoke(async () =>
        {
            Wpf.Ui.Controls.MessageBox messageBox = new()
            {
                Title = title,
                Content = message,
                CloseButtonText =
                    Application.Current.TryFindResource("General_Ok")?.ToString() ?? "OK"
            };

            await messageBox.ShowDialogAsync();
        });
    }

    #endregion

    #region Confirmation Dialog Presentation

    public Task<bool> ShowConfirmAsync(
        string title,
        string message)
    {
        return Application.Current.Dispatcher.Invoke(async () =>
        {
            Wpf.Ui.Controls.MessageBox confirmBox = new()
            {
                Title = title,
                Content = message,
                PrimaryButtonText =
                    Application.Current.TryFindResource("General_Yes")?.ToString() ?? "Yes",
                CloseButtonText =
                    Application.Current.TryFindResource("General_No")?.ToString() ?? "No"
            };

            var result =
                await confirmBox.ShowDialogAsync();

            return result == Wpf.Ui.Controls.MessageBoxResult.Primary;
        });
    }

    #endregion
}

#endregion
