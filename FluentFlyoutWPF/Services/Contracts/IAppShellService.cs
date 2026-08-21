namespace FluentFlyoutWPF.Contracts;

#region App Shell Service Contract

public interface IAppShellService
{
    #region Application Shell Operations

    void OpenSettings();
    void OpenLogsFolder();
    void SetStartupBehavior(bool enable);
    void RestartApplication();

    #endregion
}

#endregion
