using NLog;
using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Services;

#region Update Check Result

/// <summary>
/// Result of an update check.
/// </summary>
public sealed class UpdateCheckResult
{
    public bool IsUpdateAvailable { get; set; }
    public string NewestVersion { get; set; } = string.Empty;
    public string UpdateUrl { get; set; } = string.Empty;
    public DateTime CheckedAt { get; set; }
    public bool Success { get; set; }
}

#endregion

#region Update Checker Service

/// <summary>
/// Handles checking for application updates from the API.
/// </summary>
public static class UpdateChecker
{
    #region Client Fields & Constants

    private static readonly Logger Logger =
        LogManager.GetCurrentClassLogger();

    private static readonly HttpClient HttpClient =
        new() { Timeout = TimeSpan.FromSeconds(10) };

    private const string ApiEndpoint =
        "https://fluentflyout.com/api/newest-version";

    #endregion

    #region Update Checking

    /// <summary>
    /// Check for updates from the API.
    /// </summary>
    /// <param name="currentVersion">The current app version (e.g., "v2.5.0")</param>
    /// <returns>UpdateCheckResult with update information</returns>
    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(
        string currentVersion)
    {
        var result = new UpdateCheckResult
        {
            CheckedAt = DateTime.Now
        };

        try
        {
            var response =
                await HttpClient.GetStringAsync(ApiEndpoint);

            var json =
                JsonDocument.Parse(response);

            result.NewestVersion =
                json.RootElement.GetProperty("version").GetString() ?? string.Empty;

            result.UpdateUrl =
                json.RootElement.GetProperty("url").GetString() ?? string.Empty;

            result.Success = true;

            // Compare versions
            result.IsUpdateAvailable =
                currentVersion != "debug" &&
                IsNewerVersion(currentVersion, result.NewestVersion);

            Logger.Info(
                $"Update check complete. Current: {currentVersion}, " +
                $"Newest: {result.NewestVersion}, Update available: {result.IsUpdateAvailable}");
        }
        catch (HttpRequestException ex)
        {
            Logger.Info(
                $"Failed to check for updates - network error: {ex.Message}");
            result.Success = false;
        }
        catch (Exception ex)
        {
            Logger.Error(
                ex,
                "Unexpected error checking for updates");
            result.Success = false;
        }

        return result;
    }

    #endregion

    #region Version Comparison

    private static bool IsNewerVersion(
        string currentVersion,
        string newestVersion)
    {
        try
        {
            var current =
                Version.Parse(currentVersion.TrimStart('v'));

            var newest =
                Version.Parse(newestVersion.TrimStart('v'));

            return newest > current;
        }
        catch (Exception ex)
        {
            Logger.Error(
                ex,
                $"Failed to compare versions: {currentVersion} vs {newestVersion}");

            return false;
        }
    }

    #endregion
}

#endregion
