using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.Contracts;

public interface IExternalPlaybackCatalog
{
    event EventHandler? SessionsChanged;
    event EventHandler? SelectedSessionChanged;

    string? SelectedSessionId { get; }
    bool IsManualSelectionActive { get; }

    void Activate();
    void Deactivate();
    Task<IReadOnlyList<ExternalPlaybackSessionInfo>> GetSessionsAsync(CancellationToken cancellationToken);
    bool SelectSession(string sessionId);
    void ClearSelection();
}
