using System.Threading;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Contracts;

#region Track Audio Analysis Service Contract

public interface ITrackAudioAnalysisService
{
    #region Audio Analysis Operations

    Task<double> DetectFirstVocalOnsetAsync(
        string filePath,
        CancellationToken cancellationToken = default);

    #endregion
}

#endregion
