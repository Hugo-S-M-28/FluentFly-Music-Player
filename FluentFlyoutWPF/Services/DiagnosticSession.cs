using System;
using NLog;

namespace FluentFlyoutWPF.Services;

public static class DiagnosticSession
{
    public static DateTimeOffset StartedAt { get; } = DateTimeOffset.Now;
    public static string SessionId { get; } = Guid.NewGuid().ToString("N")[..12];

    public static void Initialize()
    {
        GlobalDiagnosticsContext.Set("sessionId", SessionId);
        GlobalDiagnosticsContext.Set("sessionStartedAt", StartedAt.ToString("O"));
    }
}
