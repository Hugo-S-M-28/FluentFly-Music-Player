using System;
using System.IO;

namespace FluentFlyoutWPF.Helpers.Utils;

#region File System Helper

internal static class FileSystemHelper
{
    #region Application Path Resolution

    public static string GetLogsPath()
    {
        string path =
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FluentFlyout",
                "logs");

        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }

        return path;
    }

    #endregion
}

#endregion
