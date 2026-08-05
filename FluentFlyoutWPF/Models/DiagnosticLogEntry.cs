using System;

namespace FluentFlyoutWPF.Models;

public sealed record DiagnosticLogEntry(
    DateTimeOffset Timestamp,
    string Level,
    string Logger,
    string Message,
    string? FormattedException,
    int ProcessId,
    int ThreadId,
    string SessionId
)
{
    public string Details => string.IsNullOrWhiteSpace(FormattedException)
        ? Message
        : $"{Message}{Environment.NewLine}{FormattedException}";
}
