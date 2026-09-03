using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using Windows.Media;
using Windows.Storage.Streams;
using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Services;

public class SmtcService : IDisposable
{
    #region WinRT Activation P/Invoke & Interop

    // WindowsRuntimeMarshal was removed in .NET 5+; use combase.dll directly.
    // RoGetActivationFactory with IID_ISystemMediaTransportControlsInterop returns
    // a factory pointer whose vtable we can call directly via unsafe code.

    [DllImport("combase.dll", PreserveSig = true, CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string src, int len, out IntPtr hstring);

    [DllImport("combase.dll", PreserveSig = true)]
    private static extern int WindowsDeleteString(IntPtr hstring);

    [DllImport("combase.dll", PreserveSig = true)]
    private static extern int RoGetActivationFactory(IntPtr hstring, ref Guid iid, out IntPtr factory);

    // IID of ISystemMediaTransportControlsInterop (Windows SDK)
    private static readonly Guid s_iidSmtcInterop = new("ddb0472d-c911-4a1f-86d9-dc3d71a95f5a");
    // IID of IInspectable — requested from GetForWindow so we get a pointer FromAbi can use
    private static readonly Guid s_iidIInspectable = new("AF86E2E0-B12D-4c6a-9C5A-D7AA65101E90");

    /// <summary>
    /// Obtains a <see cref="SystemMediaTransportControls"/> bound to <paramref name="hwnd"/>
    /// via direct vtable calling on ISystemMediaTransportControlsInterop.
    /// This avoids COM RCW marshalling (which doesn't support IInspectable in .NET 5+).
    /// </summary>
    private static unsafe SystemMediaTransportControls? GetSmtcForWindow(IntPtr hwnd)
    {
        const string cls = "Windows.Media.SystemMediaTransportControls";
        if (WindowsCreateString(cls, cls.Length, out var hstring) != 0) return null;
        try
        {
            var iid = s_iidSmtcInterop;
            // factoryPtr is already an ISystemMediaTransportControlsInterop* pointer.
            if (RoGetActivationFactory(hstring, ref iid, out var factoryPtr) != 0 || factoryPtr == IntPtr.Zero)
                return null;
            try
            {
                // ISystemMediaTransportControlsInterop vtable layout:
                //   [0] QueryInterface  [1] AddRef  [2] Release      (IUnknown)
                //   [3] GetIids  [4] GetRuntimeClassName  [5] GetTrustLevel  (IInspectable)
                //   [6] GetForWindow(HWND, REFIID, void**)  -> HRESULT
                var vtable = *(nint**)factoryPtr;
                var fn = (delegate* unmanaged[Stdcall]<nint, nint, Guid*, nint*, int>)vtable[6];

                var smtcIid = s_iidIInspectable;
                nint smtcPtr = 0;
                int hr = fn((nint)factoryPtr, (nint)hwnd, &smtcIid, &smtcPtr);
                if (hr < 0 || smtcPtr == 0) return null;

                // FromAbi adopts the reference (no extra AddRef); do NOT Release after this call.
                return SystemMediaTransportControls.FromAbi(smtcPtr);
            }
            finally
            {
                Marshal.Release(factoryPtr);
            }
        }
        finally
        {
            WindowsDeleteString(hstring);
        }
    }

    #endregion

    #region SMTC Controller State & Interop Dependencies

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private SystemMediaTransportControls? _smtc;
    private bool _initialized;
    private bool _isDisposed;

    public event EventHandler? PlayRequested;
    public event EventHandler? PauseRequested;
    public event EventHandler? NextRequested;
    public event EventHandler? PreviousRequested;
    public event EventHandler<TimeSpan>? PositionChangeRequested;
    public event EventHandler<bool>? ShuffleChangeRequested;
    public event EventHandler<MediaPlaybackAutoRepeatMode>? RepeatModeChangeRequested;

    public SmtcService()
    {
        // SMTC initialization is deferred: it must be invoked explicitly with a valid
        // HWND via Initialize(IntPtr hwnd) once the main window has been shown.
    }

    #endregion

    #region SMTC Window Initialization & Handlers

    /// <summary>
    /// Initializes the System Media Transport Controls and associates them with the
    /// given window handle. Safe to call multiple times; subsequent calls are no-ops.
    /// Must be called from the UI thread after the owning window has a valid HWND.
    /// </summary>
    public void Initialize(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        var app = Application.Current;
        if (app == null) return;
        if (!app.Dispatcher.CheckAccess())
        {
            app.Dispatcher.Invoke(() => Initialize(hwnd));
            return;
        }

        if (_initialized) return;

        try
        {
            _smtc = GetSmtcForWindow(hwnd);
            if (_smtc == null)
            {
                Logger.Warn("SMTC not available for this window; system media controls will be disabled.");
                return;
            }

            _smtc.IsEnabled = true;
            _smtc.IsPlayEnabled = true;
            _smtc.IsPauseEnabled = true;
            _smtc.IsNextEnabled = true;
            _smtc.IsPreviousEnabled = true;
            _smtc.IsStopEnabled = true;

            _smtc.ButtonPressed += Smtc_ButtonPressed;
            _smtc.PlaybackPositionChangeRequested += Smtc_PlaybackPositionChangeRequested;
            _smtc.ShuffleEnabledChangeRequested += Smtc_ShuffleEnabledChangeRequested;
            _smtc.AutoRepeatModeChangeRequested += Smtc_AutoRepeatModeChangeRequested;

            _initialized = true;
            Logger.Info("SMTC initialized successfully via Win32 HWND vtable interop");
        }
        catch (Exception ex)
        {
            // Failure leaves SMTC disabled; all public methods no-op when _smtc is null.
            _smtc = null;
            Logger.Warn(ex, "Failed to initialize SMTC; system media controls will be disabled.");
        }
    }

    private void Smtc_ShuffleEnabledChangeRequested(SystemMediaTransportControls sender, ShuffleEnabledChangeRequestedEventArgs args)
    {
        ShuffleChangeRequested?.Invoke(this, args.RequestedShuffleEnabled);
    }

    private void Smtc_AutoRepeatModeChangeRequested(SystemMediaTransportControls sender, AutoRepeatModeChangeRequestedEventArgs args)
    {
        RepeatModeChangeRequested?.Invoke(this, args.RequestedAutoRepeatMode);
    }

    private void Smtc_PlaybackPositionChangeRequested(SystemMediaTransportControls sender, PlaybackPositionChangeRequestedEventArgs args)
    {
        PositionChangeRequested?.Invoke(this, args.RequestedPlaybackPosition);
    }

    private void Smtc_ButtonPressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
    {
        switch (args.Button)
        {
            case SystemMediaTransportControlsButton.Play:
                PlayRequested?.Invoke(this, EventArgs.Empty);
                break;
            case SystemMediaTransportControlsButton.Pause:
                PauseRequested?.Invoke(this, EventArgs.Empty);
                break;
            case SystemMediaTransportControlsButton.Next:
                NextRequested?.Invoke(this, EventArgs.Empty);
                break;
            case SystemMediaTransportControlsButton.Previous:
                PreviousRequested?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    #endregion

    #region Media Metadata & Timeline Updating

    public async Task UpdateMetadataAsync(TrackModel? track, TimeSpan currentPosition, TimeSpan totalDuration)
    {
        if (_smtc == null) return;

        try
        {
            // Do not make the playback command wait for WinRT metadata work. The
            // first SMTC call can initialize COM/storage state and is unrelated to
            // getting the first audio buffer to the output device.
            await Task.Yield();
            var updater = _smtc.DisplayUpdater;

            if (track == null)
            {
                updater.MusicProperties.Title = string.Empty;
                updater.MusicProperties.Artist = string.Empty;
                updater.MusicProperties.AlbumTitle = string.Empty;
                updater.Thumbnail = null;
                updater.Update();
                return;
            }

            updater.Type = MediaPlaybackType.Music;
            updater.MusicProperties.Title = track.Title;
            updater.MusicProperties.Artist = track.FullArtistDisplay;
            updater.MusicProperties.AlbumTitle = track.Album;

            if (!string.IsNullOrEmpty(track.AlbumArtPath) && File.Exists(track.AlbumArtPath))
            {
                try
                {
                    var file = await global::Windows.Storage.StorageFile.GetFileFromPathAsync(track.AlbumArtPath);
                    updater.Thumbnail = RandomAccessStreamReference.CreateFromFile(file);
                }
                catch { /* Ignore thumbnail errors */ }
            }
            else
            {
                updater.Thumbnail = null;
            }

            updater.Update();
            UpdateTimeline(currentPosition, totalDuration);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Error updating SMTC metadata");
        }
    }

    public void UpdateTimeline(TimeSpan currentPosition, TimeSpan totalDuration)
    {
        if (_smtc == null || totalDuration <= TimeSpan.Zero) return;
        try
        {
            var timelineProperties = new SystemMediaTransportControlsTimelineProperties
            {
                StartTime = TimeSpan.Zero,
                MinSeekTime = TimeSpan.Zero,
                MaxSeekTime = totalDuration,
                EndTime = totalDuration,
                Position = currentPosition
            };
            _smtc.UpdateTimelineProperties(timelineProperties);
        }
        catch { /* SMTC updates can be finicky */ }
    }

    #endregion

    #region Playback State & Mode Updating

    public void UpdatePlaybackStatus(bool isPlaying)
    {
        if (_smtc != null)
        {
            _smtc.PlaybackStatus = isPlaying ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;
        }
    }

    public void UpdateShuffleRepeat(bool isShuffle, MediaPlaybackAutoRepeatMode repeatMode)
    {
        if (_smtc == null) return;
        _smtc.ShuffleEnabled = isShuffle;
        _smtc.AutoRepeatMode = repeatMode;
    }

    #endregion

    #region Resource Cleanup & SMTC Controller Teardown

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        if (_smtc != null)
        {
            try
            {
                _smtc.ButtonPressed -= Smtc_ButtonPressed;
                _smtc.PlaybackPositionChangeRequested -= Smtc_PlaybackPositionChangeRequested;
                _smtc.ShuffleEnabledChangeRequested -= Smtc_ShuffleEnabledChangeRequested;
                _smtc.AutoRepeatModeChangeRequested -= Smtc_AutoRepeatModeChangeRequested;
                _smtc.IsEnabled = false;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Error disposing SMTC");
            }
            _smtc = null;
        }

        GC.SuppressFinalize(this);
    }

    #endregion
}
