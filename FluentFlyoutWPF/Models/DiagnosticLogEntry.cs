using System;

namespace FluentFlyoutWPF.Models;

#region Diagnostic Log Entry

public sealed record DiagnosticLogEntry(
    DateTimeOffset Timestamp,
    string Level,
    string Logger,
    string Message,
    string? FormattedException,
    int ProcessId,
    int ThreadId,
    string SessionId)
{
    #region Detailed Message Presentation

    public string Details =>
        string.IsNullOrWhiteSpace(FormattedException)
            ? Message
            : $"{Message}{Environment.NewLine}{FormattedException}";

    #endregion
}

#endregion
