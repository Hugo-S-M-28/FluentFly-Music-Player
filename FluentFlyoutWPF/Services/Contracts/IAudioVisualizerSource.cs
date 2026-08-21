using System.Windows.Media;

namespace FluentFlyoutWPF.Contracts;

#region Audio Visualizer Source Contract

/// <summary>
/// Exposes the shared real-time visualizer image and keeps capture alive only
/// while at least one non-taskbar presentation is visible.
/// </summary>
public interface IAudioVisualizerSource
{
    #region Image Stream Source

    ImageSource? ImageSource { get; }

    #endregion

    #region Client Lease Management

    void AddClient();
    void RemoveClient();

    #endregion
}

#endregion
