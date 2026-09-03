namespace FluentFlyoutWPF.Contracts;

#region System Shell Service Contract

public interface ISystemShellService
{
    #region Shell Exploration Operations

    void RevealInFileExplorer(
        string filePath);

    void OpenUrl(
        string url);

    bool SendToRecycleBin(
        string filePath) => false;

    #endregion
}

#endregion
