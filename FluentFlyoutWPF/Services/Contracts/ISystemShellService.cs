namespace FluentFlyoutWPF.Contracts;

public interface ISystemShellService
{
    void RevealInFileExplorer(string filePath);
    void OpenUrl(string url);
}
