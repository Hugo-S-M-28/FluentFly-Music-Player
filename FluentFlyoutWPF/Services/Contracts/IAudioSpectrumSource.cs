namespace FluentFlyoutWPF.Contracts;

public interface IAudioSpectrumSource
{
    event Action<AudioSpectrumFrame>? SpectrumUpdated;
    AudioSpectrumFrame Current { get; }
    IDisposable AcquireClient();
}
