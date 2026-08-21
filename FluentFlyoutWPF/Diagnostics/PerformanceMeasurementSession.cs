using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.Diagnostics;

#region Performance Measurement Record Definition

public sealed record PerformanceMeasurement(
    string Scenario,
    int Iteration,
    string MachineName,
    string Framework,
    int ProcessorCount,
    DateTimeOffset StartedAtUtc,
    double ElapsedMilliseconds,
    double CpuMilliseconds,
    long ManagedHeapBefore,
    long ManagedHeapAfterGc,
    long PrivateBytesBefore,
    long PrivateBytesAfter,
    long WorkingSetBefore,
    long WorkingSetAfter,
    int HandlesBefore,
    int HandlesAfter,
    int ThreadsBefore,
    int ThreadsAfter,
    int TransientWindowCycles,
    long RetentionTrendBytes);

#endregion

#region Diagnostics Scenarios, Configuration & Fields

/// <summary>
/// Opt-in measurement attached to real application lifecycle events. Enable it with
/// FLUENTFLYOUT_PERF_OUTPUT, FLUENTFLYOUT_PERF_SCENARIO and FLUENTFLYOUT_PERF_ITERATION.
/// Each process run appends one JSON object to the selected JSONL artifact.
/// </summary>
public sealed class PerformanceMeasurementSession : IDisposable
{
    public const string StartupScenario = "startup-to-stable";
    public const string IdleScenario = "idle-30-seconds";
    public const string TransientWindowsScenario = "open-close-windows-20-cycles";
    public const string PlaybackScenario = "playback-taskbar-visualizer-30-seconds";

    private readonly string? _outputPath = Environment.GetEnvironmentVariable("FLUENTFLYOUT_PERF_OUTPUT");
    private readonly string _scenario = Environment.GetEnvironmentVariable("FLUENTFLYOUT_PERF_SCENARIO") ?? string.Empty;
    private readonly int _iteration = ParseIteration(Environment.GetEnvironmentVariable("FLUENTFLYOUT_PERF_ITERATION"));
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly List<long> _retentionSamples = [];
    private DateTimeOffset _startedAtUtc;
    private Stopwatch _stopwatch = Stopwatch.StartNew();
    private TimeSpan _cpuBefore;
    private long _managedBefore;
    private long _privateBefore;
    private long _workingSetBefore;
    private int _handlesBefore;
    private int _threadsBefore;
    private IPlaybackService? _playbackService;
    private int _transientWindowCycles;
    private int _completed;
    private bool _playbackMeasurementStarted;

    public PerformanceMeasurementSession()
    {
        CaptureBaseline();
    }

    public bool IsEnabled => !string.IsNullOrWhiteSpace(_outputPath) &&
        _scenario is StartupScenario or IdleScenario or TransientWindowsScenario or PlaybackScenario;

    #endregion

    #region Scenario State Transition Triggers & Hooks

    public void MarkStartupStable()
    {
        if (!IsEnabled) return;

        if (_scenario == StartupScenario)
        {
            Complete();
        }
        else if (_scenario == IdleScenario)
        {
            CaptureBaseline();
            _ = CompleteAfterDelayAsync(TimeSpan.FromSeconds(30));
        }
    }

    public void AttachPlayback(IPlaybackService playbackService)
    {
        if (!IsEnabled || _scenario != PlaybackScenario) return;

        _playbackService = playbackService;
        _playbackService.PropertyChanged += OnPlaybackPropertyChanged;
        TryStartPlaybackMeasurement();
    }

    public void RecordTransientWindowClosed()
    {
        if (!IsEnabled || _scenario != TransientWindowsScenario || Volatile.Read(ref _completed) != 0)
        {
            return;
        }

        Collect();
        _retentionSamples.Add(GC.GetTotalMemory(forceFullCollection: false));
        _transientWindowCycles++;
        if (_transientWindowCycles >= 20)
        {
            Complete();
        }
    }

    private void OnPlaybackPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IPlaybackService.IsPlaying))
        {
            TryStartPlaybackMeasurement();
        }
    }

    private void TryStartPlaybackMeasurement()
    {
        if (_playbackMeasurementStarted || _playbackService?.IsPlaying != true) return;

        _playbackMeasurementStarted = true;
        CaptureBaseline();
        _ = CompleteAfterDelayAsync(TimeSpan.FromSeconds(30));
    }

    private async Task CompleteAfterDelayAsync(TimeSpan delay)
    {
        await Task.Delay(delay).ConfigureAwait(false);
        Complete();
    }

    #endregion

    #region Metric Sampling, Process Snapshot & Baseline Capture

    private void CaptureBaseline()
    {
        Collect();
        _process.Refresh();
        _startedAtUtc = DateTimeOffset.UtcNow;
        _stopwatch = Stopwatch.StartNew();
        _cpuBefore = _process.TotalProcessorTime;
        _managedBefore = GC.GetTotalMemory(forceFullCollection: false);
        _privateBefore = _process.PrivateMemorySize64;
        _workingSetBefore = _process.WorkingSet64;
        _handlesBefore = _process.HandleCount;
        _threadsBefore = _process.Threads.Count;
    }

    private static int ParseIteration(string? value) =>
        int.TryParse(value, out int parsed) && parsed > 0 ? parsed : 1;

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    #endregion

    #region JSON Artifact Serialization & Resource Cleanup

    private void Complete()
    {
        if (Interlocked.Exchange(ref _completed, 1) != 0 || string.IsNullOrWhiteSpace(_outputPath)) return;

        _stopwatch.Stop();
        Collect();
        _process.Refresh();
        long managedAfter = GC.GetTotalMemory(forceFullCollection: false);
        long retentionTrend = _retentionSamples.Count >= 2
            ? _retentionSamples[^1] - _retentionSamples[0]
            : managedAfter - _managedBefore;
        var measurement = new PerformanceMeasurement(
            _scenario,
            _iteration,
            Environment.MachineName,
            Environment.Version.ToString(),
            Environment.ProcessorCount,
            _startedAtUtc,
            _stopwatch.Elapsed.TotalMilliseconds,
            (_process.TotalProcessorTime - _cpuBefore).TotalMilliseconds,
            _managedBefore,
            managedAfter,
            _privateBefore,
            _process.PrivateMemorySize64,
            _workingSetBefore,
            _process.WorkingSet64,
            _handlesBefore,
            _process.HandleCount,
            _threadsBefore,
            _process.Threads.Count,
            _transientWindowCycles,
            retentionTrend);

        string fullPath = Path.GetFullPath(_outputPath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        string json = JsonSerializer.Serialize(measurement);
        File.AppendAllText(fullPath, json + Environment.NewLine);
    }

    public void Dispose()
    {
        if (_playbackService is not null)
        {
            _playbackService.PropertyChanged -= OnPlaybackPropertyChanged;
            _playbackService = null;
        }
        _process.Dispose();
    }

    #endregion
}
