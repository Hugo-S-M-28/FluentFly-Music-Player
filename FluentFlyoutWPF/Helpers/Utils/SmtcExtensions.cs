using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Media;

namespace FluentFlyoutWPF.Helpers.Utils;

/// <summary>
/// Proporciona extensiones resistentes para las interfaces COM de SMTC
/// (System Media Transport Controls), protegiendo la aplicación de
/// COMExceptions transitorias (ERROR_NOT_READY, RPC desconectado, etc.).
/// </summary>
public static class SmtcExtensions
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    #region Reconocimiento de excepciones COM transitorias

    /// <summary>
    /// Determina si una excepción representa un error COM transitorio conocido.
    /// </summary>
    public static bool IsTransientMediaSessionException(Exception? exception)
    {
        if (exception is null)
            return false;

        if (exception is COMException comException)
            return IsTransientHResult(comException.HResult);

        if (exception is AggregateException aggregateException)
            return aggregateException.InnerExceptions.Any(IsTransientMediaSessionException);

        return exception.InnerException is not null && IsTransientMediaSessionException(exception.InnerException);
    }

    /// <summary>
    /// Comprueba si un código HResult corresponde a un estado transitorio/no disponible.
    /// </summary>
    public static bool IsTransientHResult(int hresult) =>
        hresult is
            unchecked((int)0x80070015) or // ERROR_NOT_READY
            unchecked((int)0x80070490) or // ERROR_NOT_FOUND
            unchecked((int)0x800706BA) or // RPC_S_SERVER_UNAVAILABLE
            unchecked((int)0x800706BE) or // RPC_S_CALL_FAILED
            unchecked((int)0x80010108) or // RPC_E_DISCONNECTED
            unchecked((int)0x8001010E);   // RPC_E_WRONG_THREAD

    #endregion

    #region Canalización segura de invocación y marshaling SMTC

    /// <summary>
    /// Invoca una acción asíncrona sobre la sesión, manejando el marshaling entre hilos
    /// y capturando excepciones COM transitorias.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    private static async Task<T?> InvokeSessionAsync<T>(
        GlobalSystemMediaTransportControlsSession session,
        Func<GlobalSystemMediaTransportControlsSession, Task<T>> action,
        T? fallback = default)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            // Estamos en un hilo diferente al de la UI, marshalear a la UI.
            try
            {
                return await dispatcher.InvokeAsync(async () =>
                    await ExecuteWithComHandlingAsync(() => action(session), fallback).ConfigureAwait(false)
                ).Task.Unwrap().ConfigureAwait(false);
            }
            catch (Exception ex) when (IsTransientMediaSessionException(ex))
            {
                return fallback;
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Error invocando acción SMTC a través del dispatcher.");
                return fallback;
            }
        }

        // Ya estamos en el hilo de la UI o no hay dispatcher.
        return await ExecuteWithComHandlingAsync(() => action(session), fallback).ConfigureAwait(false);
    }

    /// <summary>
    /// Invoca una acción síncrona sobre la sesión, manejando el marshaling entre hilos
    /// y capturando excepciones COM transitorias.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    private static T? InvokeSessionSync<T>(
        GlobalSystemMediaTransportControlsSession session,
        Func<GlobalSystemMediaTransportControlsSession, T?> action,
        T? fallback = default)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            try
            {
                return dispatcher.Invoke(() => ExecuteWithComHandlingSync(() => action(session), fallback));
            }
            catch (Exception ex) when (IsTransientMediaSessionException(ex))
            {
                return fallback;
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Error invocando acción SMTC síncrona a través del dispatcher.");
                return fallback;
            }
        }

        return ExecuteWithComHandlingSync(() => action(session), fallback);
    }

    /// <summary>
    /// Núcleo asíncrono de manejo de excepciones COM. Reintenta en ThreadPool si hay
    /// RPC_E_WRONG_THREAD y captura todas las excepciones transitorias.
    /// </summary>
    private static async Task<T?> ExecuteWithComHandlingAsync<T>(Func<Task<T>> action, T? fallback)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (COMException ex) when ((uint)ex.HResult == 0x8001010E) // RPC_E_WRONG_THREAD
        {
            // Reintentar en un hilo del ThreadPool.
            try
            {
                return await Task.Run(async () => await action().ConfigureAwait(false)).ConfigureAwait(false);
            }
            catch (Exception ex2) when (IsTransientMediaSessionException(ex2))
            {
                Logger.Debug(ex2, "Error COM transitorio durante reintento en segundo plano.");
                return fallback;
            }
            catch (Exception ex2)
            {
                Logger.Debug(ex2, "Fallo durante reintento en segundo plano.");
                return fallback;
            }
        }
        catch (OperationCanceledException)
        {
            return fallback;
        }
        catch (Exception ex) when (IsTransientMediaSessionException(ex))
        {
            Logger.Debug(ex, "Error COM transitorio (0x{HResult:X8}) en acción SMTC.", (ex as COMException)?.HResult ?? 0);
            return fallback;
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Fallo ejecutando acción SMTC.");
            return fallback;
        }
    }

    /// <summary>
    /// Núcleo síncrono de manejo de excepciones COM. Reintenta en el dispatcher de la UI
    /// si es posible y si ocurre RPC_E_WRONG_THREAD.
    /// </summary>
    private static T? ExecuteWithComHandlingSync<T>(Func<T?> action, T? fallback)
    {
        try
        {
            return action();
        }
        catch (COMException ex) when ((uint)ex.HResult == 0x8001010E) // RPC_E_WRONG_THREAD
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
            {
                // Intentar nuevamente en el hilo de la UI.
                try
                {
                    return dispatcher.Invoke(() => action());
                }
                catch (Exception ex2) when (IsTransientMediaSessionException(ex2))
                {
                    Logger.Debug(ex2, "Error COM transitorio durante reintento en UI.");
                    return fallback;
                }
                catch (Exception ex2)
                {
                    Logger.Debug(ex2, "Fallo durante reintento en UI.");
                    return fallback;
                }
            }
            // No hay dispatcher o ya estamos en UI, no se puede reintentar de forma segura.
            return fallback;
        }
        catch (Exception ex) when (IsTransientMediaSessionException(ex))
        {
            Logger.Debug(ex, "Error COM transitorio (0x{HResult:X8}) en acción SMTC síncrona.", (ex as COMException)?.HResult ?? 0);
            return fallback;
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Fallo ejecutando acción SMTC síncrona.");
            return fallback;
        }
    }

    #endregion

    #region Accesores seguros de propiedades SMTC

    /// <summary>
    /// Obtiene de forma segura las propiedades multimedia de la sesión.
    /// Maneja automáticamente RPC_E_WRONG_THREAD mediante marshaling entre STA y ThreadPool.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static async Task<GlobalSystemMediaTransportControlsSessionMediaProperties?> SafeTryGetMediaPropertiesAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
            return null;

        return await InvokeSessionAsync(
            session,
            async s => await s.TryGetMediaPropertiesAsync().AsTask().ConfigureAwait(false),
            null).ConfigureAwait(false);
    }

    /// <summary>
    /// Obtiene de forma segura la información de reproducción.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static GlobalSystemMediaTransportControlsSessionPlaybackInfo? SafeGetPlaybackInfo(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
            return null;

        return InvokeSessionSync(session, s => s.GetPlaybackInfo());
    }

    /// <summary>
    /// Obtiene de forma segura las propiedades de la línea de tiempo.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static GlobalSystemMediaTransportControlsSessionTimelineProperties? SafeGetTimelineProperties(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
            return null;

        return InvokeSessionSync(session, s => s.GetTimelineProperties());
    }

    #endregion

    #region Comandos seguros de control de reproducción

    /// <summary>
    /// Solicita de forma segura reproducir en la sesión.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static async Task<bool> SafeTryPlayAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
            return false;

        return await InvokeSessionAsync(
            session,
            async s => await s.TryPlayAsync().AsTask().ConfigureAwait(false),
            false).ConfigureAwait(false);
    }

    /// <summary>
    /// Solicita de forma segura pausar en la sesión.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static async Task<bool> SafeTryPauseAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
            return false;

        return await InvokeSessionAsync(
            session,
            async s => await s.TryPauseAsync().AsTask().ConfigureAwait(false),
            false).ConfigureAwait(false);
    }

    /// <summary>
    /// Solicita de forma segura saltar a la siguiente pista.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static async Task<bool> SafeTrySkipNextAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
            return false;

        return await InvokeSessionAsync(
            session,
            async s => await s.TrySkipNextAsync().AsTask().ConfigureAwait(false),
            false).ConfigureAwait(false);
    }

    /// <summary>
    /// Solicita de forma segura saltar a la pista anterior.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static async Task<bool> SafeTrySkipPreviousAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
            return false;

        return await InvokeSessionAsync(
            session,
            async s => await s.TrySkipPreviousAsync().AsTask().ConfigureAwait(false),
            false).ConfigureAwait(false);
    }

    /// <summary>
    /// Cambia de forma segura la posición de reproducción en ticks.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static async Task<bool> SafeTryChangePlaybackPositionAsync(
        this GlobalSystemMediaTransportControlsSession? session,
        long positionTicks)
    {
        if (session is null)
            return false;

        long ticks = positionTicks > 0 ? positionTicks : 1;
        return await InvokeSessionAsync(
            session,
            async s => await s.TryChangePlaybackPositionAsync(ticks).AsTask().ConfigureAwait(false),
            false).ConfigureAwait(false);
    }

    /// <summary>
    /// Actualiza de forma segura el modo aleatorio en la sesión.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static async Task<bool> SafeTryChangeShuffleActiveAsync(
        this GlobalSystemMediaTransportControlsSession? session,
        bool isShuffleActive)
    {
        if (session is null)
            return false;

        return await InvokeSessionAsync(
            session,
            async s => await s.TryChangeShuffleActiveAsync(isShuffleActive).AsTask().ConfigureAwait(false),
            false).ConfigureAwait(false);
    }

    /// <summary>
    /// Actualiza de forma segura el modo de repetición en la sesión.
    /// </summary>
    [System.Diagnostics.DebuggerStepThrough]
    [System.Diagnostics.DebuggerNonUserCode]
    public static async Task<bool> SafeTryChangeAutoRepeatModeAsync(
        this GlobalSystemMediaTransportControlsSession? session,
        MediaPlaybackAutoRepeatMode autoRepeatMode)
    {
        if (session is null)
            return false;

        return await InvokeSessionAsync(
            session,
            async s => await s.TryChangeAutoRepeatModeAsync(autoRepeatMode).AsTask().ConfigureAwait(false),
            false).ConfigureAwait(false);
    }

    #endregion
}
