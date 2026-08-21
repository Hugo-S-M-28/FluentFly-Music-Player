using FluentFlyoutWPF.Models.PagesModels;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Contracts;

#region External Playback Catalog Contract

public interface IExternalPlaybackCatalog
{
    #region Session Events

    event EventHandler? SessionsChanged;
    event EventHandler? SelectedSessionChanged;

    #endregion

    #region Session Properties

    string? SelectedSessionId { get; }
    bool IsManualSelectionActive { get; }

    #endregion

    #region Catalog Lifetime & Selection Operations

    void Activate();
    void Deactivate();
    Task<IReadOnlyList<ExternalPlaybackSessionInfo>> GetSessionsAsync(
        CancellationToken cancellationToken);
    bool SelectSession(string sessionId);
    void ClearSelection();

    #endregion
}

#endregion
