using System;
using System.Diagnostics;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace FluentFlyoutWPF.Services.Audio;

public class AppVolumeService : IAudioSessionEventsHandler, IDisposable
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly AudioDeviceMonitor _deviceMonitor;

    private MMDevice? _defaultDevice;
    private AudioSessionControl? _sessionControl;
    private bool _isDisposed;
    private float _requestedVolume = 1.0f;

    public event EventHandler<float>? VolumeChanged;

    public AppVolumeService(AudioDeviceMonitor deviceMonitor)
    {
        _deviceMonitor = deviceMonitor;
        InitializeDevice();
        _deviceMonitor.DefaultDeviceChanged += OnDefaultDeviceChanged;
    }

    private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEventArgs e) =>
        InitializeDevice();

    private void InitializeDevice()
    {
        try
        {
            CleanupSession();

            if (_defaultDevice != null)
            {
                _defaultDevice.Dispose();
                _defaultDevice = null;
            }

            using (var enumerator = new MMDeviceEnumerator())
            {
                _defaultDevice = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            }
            
            FindSession();
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to initialize app volume monitoring");
        }
    }

    private void CleanupSession()
    {
        if (_sessionControl != null)
        {
            try
            {
                _sessionControl.UnRegisterEventClient(this);
                _sessionControl.Dispose();
                _sessionControl = null;
            }
            catch { }
        }
    }

    private bool FindSession()
    {
        try
        {
            if (_defaultDevice == null) return false;

            if (_sessionControl != null)
            {
                ApplyRequestedVolume();
                return true;
            }

            var sessionManager = _defaultDevice.AudioSessionManager;
            sessionManager.RefreshSessions();

            int processId = Environment.ProcessId;

            bool found = false;
            for (int i = 0; i < sessionManager.Sessions.Count; i++)
            {
                var session = sessionManager.Sessions[i];
                if (!found && session.GetProcessID == (uint)processId)
                {
                    _sessionControl = session;
                    _sessionControl.RegisterEventClient(this);

                    try
                    {
                        // Explicitly set the session branding for the Volume Mixer
                        _sessionControl.DisplayName = "FluentFlyout";
                        _sessionControl.IconPath = Environment.ProcessPath ?? string.Empty;
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn(ex, "Failed to set audio session branding");
                    }

                    Logger.Info($"AppVolumeService bound to session for PID: {processId}");
                    ApplyRequestedVolume();
                    found = true;
                }
                else
                {
                    session.Dispose();
                }
            }

            if (found) return true;

            Logger.Info("AppVolumeService: Could not find audio session for current process.");
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Error searching for audio session");
        }
        return false;
    }

    public void OnVolumeChanged(float volume, bool isMuted)
    {
        VolumeChanged?.Invoke(this, volume);
    }

    public void OnDisplayNameChanged(string displayName) { }
    public void OnIconPathChanged(string iconPath) { }
    public void OnChannelVolumeChanged(uint channelCount, IntPtr newVolumes, uint channelIndex) { }
    public void OnGroupingParamChanged(ref Guid groupingId) { }
    public void OnStateChanged(AudioSessionState state) { }
    public void OnSessionDisconnected(AudioSessionDisconnectReason disconnectReason) { }

    public void SetVolume(float volume)
    {
        _requestedVolume = Math.Clamp(volume, 0f, 1f);

        try
        {
            if (_sessionControl != null)
            {
                _sessionControl.SimpleAudioVolume.Volume = _requestedVolume;
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to set app volume");
        }
    }

    public void RefreshSession()
    {
        if (_isDisposed)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                if (!FindSession())
                {
                    // The audio session can appear shortly after WaveOut starts.
                    await Task.Delay(500).ConfigureAwait(false);
                    if (!_isDisposed)
                    {
                        FindSession();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Deferred audio-session refresh failed.");
            }
        });
    }

    private void ApplyRequestedVolume()
    {
        try
        {
            _sessionControl?.SimpleAudioVolume.Volume = _requestedVolume;
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to apply requested application volume.");
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        _deviceMonitor.DefaultDeviceChanged -= OnDefaultDeviceChanged;

        if (_sessionControl != null)
        {
            _sessionControl.UnRegisterEventClient(this);
            _sessionControl.Dispose();
        }

        if (_defaultDevice != null)
        {
            _defaultDevice.Dispose();
            _defaultDevice = null;
        }

        GC.SuppressFinalize(this);
    }
}
