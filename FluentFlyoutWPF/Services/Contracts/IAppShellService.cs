namespace FluentFlyoutWPF.Contracts;

public interface IAppShellService
{
    void OpenSettings();
    void OpenLogsFolder();
    void SetStartupBehavior(bool enable);
    void RestartApplication();
}
