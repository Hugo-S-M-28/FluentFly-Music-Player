namespace FluentFlyoutWPF.Contracts;

public interface ITrackAudioAnalysisService
{
    Task<double> DetectFirstVocalOnsetAsync(
        string filePath,
        CancellationToken cancellationToken = default);
}
