using NLog;
using System;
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
/// Proporciona funcionalidad para comprobar actualizaciones de la aplicación.
/// Esta implementación es un stub que funciona completamente offline, sin realizar
/// ninguna solicitud de red. Las comprobaciones automáticas están deshabilitadas.
/// </summary>
public static class UpdateChecker
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Comprueba si hay actualizaciones disponibles. Debido a que la aplicación
    /// funciona 100% offline, esta comprobación siempre devuelve un resultado
    /// indicando que no hay actualizaciones y que la operación no tuvo éxito.
    /// </summary>
    /// <param name="currentVersion">La versión actual de la aplicación.</param>
    /// <returns>
    /// Una tarea que representa la operación asíncrona y que contiene un
    /// <see cref="UpdateCheckResult"/> con la información de la comprobación.
    /// </returns>
    public static Task<UpdateCheckResult> CheckForUpdatesAsync(string currentVersion)
    {
        Logger.Debug("Automatic update check is disabled. App runs fully offline.");
        return Task.FromResult(new UpdateCheckResult
        {
            CheckedAt = DateTime.Now,
            Success = false,
            IsUpdateAvailable = false
        });
    }
}

#endregion
