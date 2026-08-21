using System;
using System.IO;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Environment Path Resolver

/// <summary>
/// Resolves paths that contain environment variables without changing the
/// portable value stored in user settings.
/// </summary>
public static class EnvironmentPathResolver
{
    #region Standard Music Folder Constants

    public const string UserMusicPath = @"%USERPROFILE%\Music";
    public const string PublicMusicPath = @"%PUBLIC%\Music";

    #endregion

    #region Path Resolution & Variable Expansion

    public static bool TryResolve(
        string? configuredPath,
        out string resolvedPath)
    {
        resolvedPath = string.Empty;

        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return false;
        }

        try
        {
            string expandedPath =
                Environment.ExpandEnvironmentVariables(configuredPath.Trim());

            resolvedPath =
                Path.GetFullPath(expandedPath);

            return !string.IsNullOrWhiteSpace(resolvedPath);
        }
        catch (Exception)
        {
            return false;
        }
    }

    #endregion

    #region Path Normalization & Identity Comparison

    public static string GetComparisonKey(
        string configuredPath)
    {
        string value =
            TryResolve(configuredPath, out string resolvedPath)
                ? resolvedPath
                : configuredPath.Trim();

        return Path.TrimEndingDirectorySeparator(value)
            .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
    }

    public static bool RefersToSamePath(
        string firstPath,
        string secondPath)
    {
        return string.Equals(
            GetComparisonKey(firstPath),
            GetComparisonKey(secondPath),
            StringComparison.OrdinalIgnoreCase);
    }

    #endregion
}

#endregion
