using System.Collections.Concurrent;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Management.Deployment;

namespace FluentFlyoutWPF.Helpers.Utils;

/// <summary>
/// Resolves the localized display name of packaged Windows applications from
/// the package family name exposed by SMTC session identifiers.
/// </summary>
public static class PackageDisplayNameResolver
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    #region Concurrent Metadata Cache & Public Resolution API

    private static readonly ConcurrentDictionary<
        string,
        Lazy<Task<PackageApplicationMetadata?>>> MetadataCache =
        new(StringComparer.OrdinalIgnoreCase);

    public static async Task<PackageApplicationMetadata?> TryResolveMetadataAsync(
        string? sessionId)
    {
        string? familyName = GetPackageFamilyName(sessionId);
        if (familyName is null)
        {
            return null;
        }

        Lazy<Task<PackageApplicationMetadata?>> lazyMetadata = MetadataCache.GetOrAdd(
            familyName,
            static name => new Lazy<Task<PackageApplicationMetadata?>>(
                () => ResolvePackageMetadataAsync(name),
                LazyThreadSafetyMode.ExecutionAndPublication));

        try
        {
            PackageApplicationMetadata? metadata =
                await lazyMetadata.Value.ConfigureAwait(false);
            if (metadata is null)
            {
                MetadataCache.TryRemove(familyName, out _);
            }

            return metadata;
        }
        catch (Exception ex)
        {
            MetadataCache.TryRemove(familyName, out _);
            Logger.Debug(ex,
                "Could not resolve metadata for package family {PackageFamilyName}.",
                familyName);
            return null;
        }
    }

    #endregion

    #region Session ID Parsing & Package Family Extraction

    internal static string? GetPackageFamilyName(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        string value = sessionId.Trim();
        int appSeparator = value.IndexOf('!');
        if (appSeparator > 0)
        {
            value = value[..appSeparator];
        }

        return value.Contains('_', StringComparison.Ordinal)
            ? value
            : null;
    }

    #endregion

    #region Windows AppModel PackageManager Metadata Retrieval

    private static async Task<PackageApplicationMetadata?> ResolvePackageMetadataAsync(
        string familyName)
    {
        try
        {
            var packageManager = new PackageManager();
            global::Windows.ApplicationModel.Package? package = packageManager
                .FindPackagesForUser(string.Empty)
                .FirstOrDefault(package =>
                    string.Equals(
                        package.Id.FamilyName,
                        familyName,
                        StringComparison.OrdinalIgnoreCase));

            if (package is null)
            {
                return null;
            }

            string? displayName = package.DisplayName;

            if (string.IsNullOrWhiteSpace(displayName) ||
                displayName.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
            {
                displayName = null;
            }

            ImageSource? icon = null;
            if (package.Logo is not null)
            {
                string? logoPath = ResolvePackageLogoPath(package);
                if (logoPath is not null)
                {
                    icon = await LoadFrozenBitmapAsync(logoPath).ConfigureAwait(false);
                }
            }

            return new PackageApplicationMetadata(displayName?.Trim(), icon);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex,
                "Could not resolve metadata for package family {PackageFamilyName}.",
                familyName);
            return null;
        }
    }

    #endregion

    #region Package Logo Discovery & Bitmap Loading Engine

    private static string? ResolvePackageLogoPath(
        global::Windows.ApplicationModel.Package package)
    {
        try
        {
            string relativePath = Uri
                .UnescapeDataString(package.Logo.AbsolutePath)
                .TrimStart('/', '\\')
                .Replace('/', Path.DirectorySeparatorChar);
            string candidate = Path.Combine(package.InstalledLocation.Path, relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            string? directory = Path.GetDirectoryName(candidate);
            if (directory is null || !Directory.Exists(directory))
            {
                return null;
            }

            string fileName = Path.GetFileNameWithoutExtension(candidate);
            string extension = Path.GetExtension(candidate);
            return Directory
                .EnumerateFiles(directory, $"{fileName}*{extension}")
                .OrderByDescending(GetLogoCandidateScore)
                .FirstOrDefault();
        }
        catch (Exception ex)
        {
            Logger.Debug(ex,
                "Could not locate the logo for package {PackageFamilyName}.",
                package.Id.FamilyName);
            return null;
        }
    }

    private static int GetLogoCandidateScore(string path)
    {
        string fileName = Path.GetFileNameWithoutExtension(path);
        if (fileName.Contains("targetsize-64", StringComparison.OrdinalIgnoreCase))
            return 400;
        if (fileName.Contains("targetsize-48", StringComparison.OrdinalIgnoreCase))
            return 350;
        if (fileName.Contains("scale-200", StringComparison.OrdinalIgnoreCase))
            return 300;
        if (fileName.Contains("scale-150", StringComparison.OrdinalIgnoreCase))
            return 250;
        if (fileName.Contains("scale-100", StringComparison.OrdinalIgnoreCase))
            return 200;
        return 100;
    }

    private static async Task<BitmapImage?> LoadFrozenBitmapAsync(string path)
    {
        try
        {
            await using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 4096,
                useAsync: true);

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 96;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Could not load package logo from {LogoPath}.", path);
            return null;
        }
    }

    #endregion
}

#region Domain Data Model

public sealed record PackageApplicationMetadata(
    string? DisplayName,
    ImageSource? Icon);

#endregion
