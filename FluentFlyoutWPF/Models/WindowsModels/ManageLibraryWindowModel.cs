using System.IO;

namespace FluentFlyoutWPF.Models.WindowsModels;

public sealed class ManageLibraryWindowModel
{
    public bool TryNormalizePath(string? candidate, out string normalizedPath)
    {
        normalizedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        string trimmed = candidate.Trim().Trim('"');
        if (trimmed.Length == 0)
        {
            return false;
        }

        normalizedPath = Path.TrimEndingDirectorySeparator(trimmed);
        return normalizedPath.Length > 0;
    }

    public bool CanAddPath(string? candidate, IEnumerable<string> existingPaths, out string normalizedPath)
    {
        ArgumentNullException.ThrowIfNull(existingPaths);
        if (!TryNormalizePath(candidate, out normalizedPath))
        {
            return false;
        }

        string candidatePath = normalizedPath;
        return !existingPaths.Any(existing =>
            TryNormalizePath(existing, out string normalizedExisting) &&
            string.Equals(normalizedExisting, candidatePath, StringComparison.OrdinalIgnoreCase));
    }
}
