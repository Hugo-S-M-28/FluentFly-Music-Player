using Microsoft.Win32;
using System.Windows;

namespace FluentFlyoutWPF.Services;

#region File Dialog Service

public class FileDialogService : IFileDialogService
{
    #region Open File Dialog

    public string? OpenFile(
        string title,
        string filter)
    {
        return Application.Current.Dispatcher.Invoke(() =>
        {
            var dialog = new OpenFileDialog
            {
                Title = title,
                Filter = filter
            };

            if (dialog.ShowDialog() == true)
            {
                return dialog.FileName;
            }

            return null;
        });
    }

    #endregion

    #region Save File Dialog

    public string? SaveFile(
        string title,
        string filter,
        string defaultFileName = "")
    {
        return Application.Current.Dispatcher.Invoke(() =>
        {
            var dialog = new SaveFileDialog
            {
                Title = title,
                Filter = filter,
                FileName = defaultFileName
            };

            if (dialog.ShowDialog() == true)
            {
                return dialog.FileName;
            }

            return null;
        });
    }

    #endregion
}

#endregion
