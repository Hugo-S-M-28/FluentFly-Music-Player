using NLog;
using System;

namespace FluentFlyoutWPF.Services;

#region Diagnostic Session

public static class DiagnosticSession
{
    #region Session Metadata

    public static DateTimeOffset StartedAt { get; } = DateTimeOffset.Now;
    public static string SessionId { get; } = Guid.NewGuid().ToString("N")[..12];

    #endregion

    #region Diagnostics Initialization

    public static void Initialize()
    {
        GlobalDiagnosticsContext.Set(
            "sessionId",
            SessionId);

        GlobalDiagnosticsContext.Set(
            "sessionStartedAt",
            StartedAt.ToString("O"));
    }

    #endregion
}

#endregion
