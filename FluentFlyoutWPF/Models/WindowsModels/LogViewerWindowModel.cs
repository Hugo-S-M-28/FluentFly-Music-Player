using System;

namespace FluentFlyoutWPF.Models.WindowsModels;

#region Log Viewer Window Model

public sealed record LogViewerWindowModel(
    bool FilterTrace = true,
    bool FilterDebug = true,
    bool FilterInfo = true,
    bool FilterWarn = true,
    bool FilterError = true,
    string SearchText = "",
    bool AutoScroll = true,
    bool IsPaused = false)
{
    #region Filtering Rules

    public bool MatchesFilter(
        DiagnosticLogEntry entry,
        bool filterTrace,
        bool filterDebug,
        bool filterInfo,
        bool filterWarn,
        bool filterError,
        string searchText)
    {
        bool levelMatches = entry.Level.ToUpperInvariant() switch
        {
            "TRACE" => filterTrace,
            "DEBUG" => filterDebug,
            "INFO" => filterInfo,
            "WARN" or "WARNING" => filterWarn,
            "ERROR" or "FATAL" => filterError,
            _ => true
        };

        if (!levelMatches)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(searchText))
        {
            return true;
        }

        string query = searchText.Trim();
        return entry.Message.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               entry.Logger.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               (entry.FormattedException?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    #endregion

    #region Export & Copy Formatting

    public string FormatEntryForCopy(
        DiagnosticLogEntry entry)
    {
        return $"{entry.Timestamp:O} | {entry.Level.ToUpperInvariant()} | " +
               $"session={entry.SessionId} | pid={entry.ProcessId} | " +
               $"thread={entry.ThreadId} | {entry.Logger} | " +
               entry.Details;
    }

    #endregion
}

#endregion
