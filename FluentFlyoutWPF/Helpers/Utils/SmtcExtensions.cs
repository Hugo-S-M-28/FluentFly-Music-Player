using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Media;

namespace FluentFlyoutWPF.Helpers.Utils;

/// <summary>
/// Provides resilient extensions and helpers for Windows SMTC (System Media Transport Controls)
/// WinRT COM interfaces, protecting the application from transient COMExceptions (such as 0x80070015 ERROR_NOT_READY,
/// RPC disconnection, or session termination).
/// </summary>
public static class SmtcExtensions
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    #region Transient COM Exception Recognition

    /// <summary>
    /// Determines whether an exception represents a known transient Windows media session COM error.
    /// </summary>
    public static bool IsTransientMediaSessionException(Exception? exception)
    {
        if (exception is null)
        {
            return false;
        }

        if (exception is COMException comException)
        {
            return IsTransientHResult(comException.HResult);
        }

        if (exception is AggregateException aggregateException)
        {
            return aggregateException.InnerExceptions.Any(IsTransientMediaSessionException);
        }

        return exception.InnerException is not null && IsTransientMediaSessionException(exception.InnerException);
    }

    /// <summary>
    /// Checks if an HResult code corresponds to a transient/unavailable SMTC state.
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

    #region Safe SMTC Property Accessors

    /// <summary>
    /// Safely retrieves media properties from the control session without propagating COMExceptions.
    /// </summary>
    public static async Task<GlobalSystemMediaTransportControlsSessionMediaProperties?> SafeTryGetMediaPropertiesAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
        {
            return null;
        }

        try
        {
            return await session.TryGetMediaPropertiesAsync().AsTask().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex) when (IsTransientMediaSessionException(ex))
        {
            Logger.Debug(ex, "Transient COM error (0x{HResult:X8}) while reading media properties.",
                (ex as COMException)?.HResult ?? 0);
            return null;
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Failed to read media properties for SMTC session.");
            return null;
        }
    }

    /// <summary>
    /// Safely retrieves playback information without propagating COMExceptions.
    /// </summary>
    public static GlobalSystemMediaTransportControlsSessionPlaybackInfo? SafeGetPlaybackInfo(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
        {
            return null;
        }

        try
        {
            return session.GetPlaybackInfo();
        }
        catch (Exception ex) when (IsTransientMediaSessionException(ex))
        {
            Logger.Debug(ex, "Transient COM error (0x{HResult:X8}) while reading playback info.",
                (ex as COMException)?.HResult ?? 0);
            return null;
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Failed to read playback info for SMTC session.");
            return null;
        }
    }

    /// <summary>
    /// Safely retrieves timeline properties without propagating COMExceptions.
    /// </summary>
    public static GlobalSystemMediaTransportControlsSessionTimelineProperties? SafeGetTimelineProperties(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
        {
            return null;
        }

        try
        {
            return session.GetTimelineProperties();
        }
        catch (Exception ex) when (IsTransientMediaSessionException(ex))
        {
            Logger.Debug(ex, "Transient COM error (0x{HResult:X8}) while reading timeline properties.",
                (ex as COMException)?.HResult ?? 0);
            return null;
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Failed to read timeline properties for SMTC session.");
            return null;
        }
    }

    #endregion

    #region Safe Playback Control Commands

    /// <summary>
    /// Safely requests play on the session.
    /// </summary>
    public static async Task<bool> SafeTryPlayAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TryPlayAsync().AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "SafeTryPlayAsync failed for external session.");
            return false;
        }
    }

    /// <summary>
    /// Safely requests pause on the session.
    /// </summary>
    public static async Task<bool> SafeTryPauseAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TryPauseAsync().AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "SafeTryPauseAsync failed for external session.");
            return false;
        }
    }

    /// <summary>
    /// Safely requests skipping to the next track on the session.
    /// </summary>
    public static async Task<bool> SafeTrySkipNextAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TrySkipNextAsync().AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "SafeTrySkipNextAsync failed for external session.");
            return false;
        }
    }

    /// <summary>
    /// Safely requests skipping to the previous track on the session.
    /// </summary>
    public static async Task<bool> SafeTrySkipPreviousAsync(
        this GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TrySkipPreviousAsync().AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "SafeTrySkipPreviousAsync failed for external session.");
            return false;
        }
    }

    /// <summary>
    /// Safely changes the playback position in ticks on the session.
    /// </summary>
    public static async Task<bool> SafeTryChangePlaybackPositionAsync(
        this GlobalSystemMediaTransportControlsSession? session,
        long positionTicks)
    {
        if (session is null)
        {
            return false;
        }

        try
        {
            long ticks = positionTicks > 0 ? positionTicks : 1;
            return await session.TryChangePlaybackPositionAsync(ticks).AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "SafeTryChangePlaybackPositionAsync failed for external session.");
            return false;
        }
    }

    /// <summary>
    /// Safely updates shuffle mode on the session.
    /// </summary>
    public static async Task<bool> SafeTryChangeShuffleActiveAsync(
        this GlobalSystemMediaTransportControlsSession? session,
        bool isShuffleActive)
    {
        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TryChangeShuffleActiveAsync(isShuffleActive).AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "SafeTryChangeShuffleActiveAsync failed for external session.");
            return false;
        }
    }

    /// <summary>
    /// Safely updates repeat mode on the session.
    /// </summary>
    public static async Task<bool> SafeTryChangeAutoRepeatModeAsync(
        this GlobalSystemMediaTransportControlsSession? session,
        MediaPlaybackAutoRepeatMode autoRepeatMode)
    {
        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TryChangeAutoRepeatModeAsync(autoRepeatMode).AsTask().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "SafeTryChangeAutoRepeatModeAsync failed for external session.");
            return false;
        }
    }

    #endregion
}
