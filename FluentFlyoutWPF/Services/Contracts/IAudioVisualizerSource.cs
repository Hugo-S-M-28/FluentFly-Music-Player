using System.Windows.Media;

namespace FluentFlyoutWPF.Contracts;

/// <summary>
/// Exposes the shared real-time visualizer image and keeps capture alive only
/// while at least one non-taskbar presentation is visible.
/// </summary>
public interface IAudioVisualizerSource
{
    ImageSource? ImageSource { get; }
    void AddClient();
    void RemoveClient();
}
