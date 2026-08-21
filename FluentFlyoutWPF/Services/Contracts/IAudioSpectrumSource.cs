using System;

namespace FluentFlyoutWPF.Contracts;

#region Audio Spectrum Source Contract

public interface IAudioSpectrumSource
{
    #region Spectrum Events

    event Action<AudioSpectrumFrame>? SpectrumUpdated;

    #endregion

    #region Frame Access & Client Leases

    AudioSpectrumFrame Current { get; }
    IDisposable AcquireClient();

    #endregion
}

#endregion
