using NAudio.CoreAudioApi;

namespace FluentFlyoutWPF.Services.Audio;

public class AudioDeviceMonitor : IDisposable
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private MMDeviceEnumerator? _deviceEnumerator;
    private MMDeviceNotificationClient? _notificationClient;

    public event EventHandler<DefaultDeviceChangedEventArgs>? DefaultDeviceChanged;

    public AudioDeviceMonitor()
    {
        Initialize();
    }

    private void Initialize()
    {
        try
        {
            _deviceEnumerator = new MMDeviceEnumerator();
            _notificationClient = _deviceEnumerator.CreateNotificationClient();
            _notificationClient.DefaultDeviceChanged += OnDefaultDeviceChanged;
            
            Logger.Info("Audio device monitoring initialized");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to initialize audio device monitoring");
        }
    }

    private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEventArgs e)
    {
        DefaultDeviceChanged?.Invoke(this, e);
    }

    public MMDevice? GetDefaultRenderDevice()
    {
        try
        {
            return _deviceEnumerator?.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to get default render device");
            return null;
        }
    }

    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_notificationClient != null)
        {
            _notificationClient.DefaultDeviceChanged -= OnDefaultDeviceChanged;
            _notificationClient.Dispose();
            _notificationClient = null;
        }

        _deviceEnumerator?.Dispose();
        _deviceEnumerator = null;

        GC.SuppressFinalize(this);
    }
}
