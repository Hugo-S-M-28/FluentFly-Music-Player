using System.IO;

namespace FluentFlyoutWPF.Helpers.Utils;

/// <summary>
/// Resolves paths that contain environment variables without changing the
/// portable value stored in user settings.
/// </summary>
public static class EnvironmentPathResolver
{
    public const string UserMusicPath = @"%USERPROFILE%\Music";
    public const string PublicMusicPath = @"%PUBLIC%\Music";

    public static bool TryResolve(string? configuredPath, out string resolvedPath)
    {
        resolvedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return false;
        }

        try
        {
            string expandedPath = Environment
                .ExpandEnvironmentVariables(configuredPath.Trim());

            resolvedPath = Path.GetFullPath(expandedPath);
            return !string.IsNullOrWhiteSpace(resolvedPath);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string GetComparisonKey(string configuredPath)
    {
        string value = TryResolve(configuredPath, out string resolvedPath)
            ? resolvedPath
            : configuredPath.Trim();

        return Path.TrimEndingDirectorySeparator(value)
            .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
    }

    public static bool RefersToSamePath(string firstPath, string secondPath)
    {
        return string.Equals(
            GetComparisonKey(firstPath),
            GetComparisonKey(secondPath),
            StringComparison.OrdinalIgnoreCase);
    }
}
