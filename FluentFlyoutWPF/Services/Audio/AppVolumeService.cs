using System;
using System.Diagnostics;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace FluentFlyoutWPF.Services.Audio;

public sealed class AppVolumeService : IAudioSessionEventsHandler, IDisposable
{
    #region Dependencies & Service State

    private static readonly NLog.Logger Logger =
        NLog.LogManager.GetCurrentClassLogger();

    private readonly AudioDeviceMonitor _deviceMonitor;

    private MMDevice? _defaultDevice;
    private AudioSessionControl? _sessionControl;

    private bool _isDisposed;
    private float _requestedVolume = 1.0f;

    public event EventHandler<float>? VolumeChanged;

    #endregion

    #region Service Initialization

    public AppVolumeService(AudioDeviceMonitor deviceMonitor)
    {
        _deviceMonitor = deviceMonitor;

        _deviceMonitor.DefaultDeviceChanged +=
            OnDefaultDeviceChanged;

        InitializeDevice();
    }

    #endregion

    #region Audio Device Lifecycle

    private void OnDefaultDeviceChanged(
        object? sender,
        DefaultDeviceChangedEventArgs e)
    {
        InitializeDevice();
    }

    private void InitializeDevice()
    {
        if (_isDisposed)
        {
            return;
        }

        try
        {
            ReleaseAudioSession();
            ReleaseDefaultDevice();

            _defaultDevice = GetDefaultRenderDevice();

            if (_defaultDevice == null)
            {
                return;
            }

            TryBindApplicationSession();
        }
        catch (Exception ex)
        {
            Logger.Error(
                ex,
                "Failed to initialize app volume monitoring");
        }
    }

    private static MMDevice? GetDefaultRenderDevice()
    {
        using var enumerator =
            new MMDeviceEnumerator();

        return enumerator.GetDefaultAudioEndpoint(
            DataFlow.Render,
            Role.Multimedia);
    }

    private void ReleaseDefaultDevice()
    {
        if (_defaultDevice == null)
        {
            return;
        }

        _defaultDevice.Dispose();
        _defaultDevice = null;
    }

    #endregion

    #region Audio Session Discovery

    private bool TryBindApplicationSession()
    {
        try
        {
            if (_defaultDevice == null)
            {
                return false;
            }

            if (_sessionControl != null)
            {
                ApplyRequestedVolume();
                return true;
            }

            var sessionManager =
                _defaultDevice.AudioSessionManager;

            sessionManager.RefreshSessions();

            int currentProcessId =
                Environment.ProcessId;

            for (int index = 0;
                 index < sessionManager.Sessions.Count;
                 index++)
            {
                AudioSessionControl session =
                    sessionManager.Sessions[index];

                if (session.GetProcessID !=
                    (uint)currentProcessId)
                {
                    session.Dispose();
                    continue;
                }

                BindAudioSession(
                    session,
                    currentProcessId);

                return true;
            }

            Logger.Info(
                "AppVolumeService: Could not find audio session " +
                "for current process.");

            return false;
        }
        catch (Exception ex)
        {
            Logger.Warn(
                ex,
                "Error searching for audio session");

            return false;
        }
    }

    private void BindAudioSession(
        AudioSessionControl session,
        int processId)
    {
        _sessionControl = session;

        _sessionControl.RegisterEventClient(this);

        ConfigureSessionBranding();

        Logger.Info(
            $"AppVolumeService bound to session for PID: {processId}");

        ApplyRequestedVolume();
    }

    private void ConfigureSessionBranding()
    {
        if (_sessionControl == null)
        {
            return;
        }

        try
        {
            _sessionControl.DisplayName =
                "FluentFlyout";

            _sessionControl.IconPath =
                Environment.ProcessPath ??
                string.Empty;
        }
        catch (Exception ex)
        {
            Logger.Warn(
                ex,
                "Failed to set audio session branding");
        }
    }

    private void ReleaseAudioSession()
    {
        if (_sessionControl == null)
        {
            return;
        }

        try
        {
            _sessionControl.UnRegisterEventClient(
                this);
        }
        catch (Exception ex)
        {
            Logger.Debug(
                ex,
                "Failed to unregister audio session event client.");
        }

        _sessionControl.Dispose();
        _sessionControl = null;
    }

    #endregion

    #region Session Refresh

    public void RefreshSession()
    {
        if (_isDisposed)
        {
            return;
        }

        _ = RefreshSessionAsync();
    }

    private async Task RefreshSessionAsync()
    {
        try
        {
            if (TryBindApplicationSession())
            {
                return;
            }

            // The audio session can appear shortly after
            // WaveOut starts.
            await Task.Delay(500)
                .ConfigureAwait(false);

            if (_isDisposed)
            {
                return;
            }

            TryBindApplicationSession();
        }
        catch (Exception ex)
        {
            Logger.Warn(
                ex,
                "Deferred audio-session refresh failed.");
        }
    }

    #endregion

    #region Volume State

    public void SetVolume(float volume)
    {
        _requestedVolume =
            Math.Clamp(volume, 0f, 1f);

        ApplyRequestedVolume();
    }

    private void ApplyRequestedVolume()
    {
        if (_sessionControl == null)
        {
            return;
        }

        try
        {
            _sessionControl
                .SimpleAudioVolume
                .Volume = _requestedVolume;
        }
        catch (Exception ex)
        {
            Logger.Warn(
                ex,
                "Failed to apply requested application volume.");
        }
    }

    #endregion

    #region WASAPI Session Events

    public void OnVolumeChanged(
        float volume,
        bool isMuted)
    {
        VolumeChanged?.Invoke(
            this,
            volume);
    }

    public void OnDisplayNameChanged(
        string displayName)
    {
    }

    public void OnIconPathChanged(
        string iconPath)
    {
    }

    public void OnChannelVolumeChanged(
        uint channelCount,
        IntPtr newVolumes,
        uint channelIndex)
    {
    }

    public void OnGroupingParamChanged(
        ref Guid groupingId)
    {
    }

    public void OnStateChanged(
        AudioSessionState state)
    {
    }

    public void OnSessionDisconnected(
        AudioSessionDisconnectReason disconnectReason)
    {
    }

    #endregion

    #region Service Disposal

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;

        _deviceMonitor.DefaultDeviceChanged -=
            OnDefaultDeviceChanged;

        ReleaseAudioSession();
        ReleaseDefaultDevice();

        GC.SuppressFinalize(this);
    }

    #endregion
}
