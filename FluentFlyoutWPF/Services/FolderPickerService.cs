using System.Windows;
using System.Windows.Forms;

namespace FluentFlyoutWPF.Services;

#region Folder Picker Service

public class FolderPickerService : IFolderPickerService
{
    #region Folder Browser Dialog

    public string? PickFolder(
        string description)
    {
        return System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = description,
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false
            };

            return dialog.ShowDialog() == DialogResult.OK
                ? dialog.SelectedPath
                : null;
        });
    }

    #endregion
}

#endregion
