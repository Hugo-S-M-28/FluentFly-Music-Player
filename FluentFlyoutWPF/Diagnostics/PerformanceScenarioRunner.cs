using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace FluentFlyoutWPF.Diagnostics;

public sealed record PerformanceScenario(
    string Name,
    Func<CancellationToken, Task> ExecuteAsync);

public sealed record PerformanceSample(
    string Scenario,
    int Iteration,
    DateTimeOffset StartedAt,
    double ElapsedMilliseconds,
    double CpuMilliseconds,
    long ManagedHeapBefore,
    long ManagedHeapAfter,
    long PrivateBytesBefore,
    long PrivateBytesAfter,
    long WorkingSetBefore,
    long WorkingSetAfter,
    int HandlesBefore,
    int HandlesAfter,
    int ThreadsBefore,
    int ThreadsAfter);

/// <summary>
/// Executes repeatable in-process UI scenarios and writes raw samples as JSON.
/// Median comparison intentionally lives outside the runner so the same artifact
/// can be compared with a baseline captured on the same machine.
/// </summary>
public sealed class PerformanceScenarioRunner
{
    public async Task<IReadOnlyList<PerformanceSample>> RunAsync(
        IEnumerable<PerformanceScenario> scenarios,
        string outputPath,
        int iterations = 5,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        var samples = new List<PerformanceSample>();
        foreach (PerformanceScenario scenario in scenarios)
        {
            for (int iteration = 1; iteration <= iterations; iteration++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Collect();
                using Process process = Process.GetCurrentProcess();
                process.Refresh();

                DateTimeOffset startedAt = DateTimeOffset.UtcNow;
                TimeSpan cpuBefore = process.TotalProcessorTime;
                long heapBefore = GC.GetTotalMemory(forceFullCollection: false);
                long privateBefore = process.PrivateMemorySize64;
                long workingSetBefore = process.WorkingSet64;
                int handlesBefore = process.HandleCount;
                int threadsBefore = process.Threads.Count;
                var stopwatch = Stopwatch.StartNew();

                await scenario.ExecuteAsync(cancellationToken).ConfigureAwait(true);

                stopwatch.Stop();
                process.Refresh();
                samples.Add(new PerformanceSample(
                    scenario.Name,
                    iteration,
                    startedAt,
                    stopwatch.Elapsed.TotalMilliseconds,
                    (process.TotalProcessorTime - cpuBefore).TotalMilliseconds,
                    heapBefore,
                    GC.GetTotalMemory(forceFullCollection: false),
                    privateBefore,
                    process.PrivateMemorySize64,
                    workingSetBefore,
                    process.WorkingSet64,
                    handlesBefore,
                    process.HandleCount,
                    threadsBefore,
                    process.Threads.Count));
            }
        }

        string? directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using FileStream stream = File.Create(outputPath);
        await JsonSerializer.SerializeAsync(
            stream,
            samples,
            new JsonSerializerOptions { WriteIndented = true },
            cancellationToken);
        return samples;
    }

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}

public static class StandardPerformanceScenarios
{
    public static IReadOnlyList<PerformanceScenario> Create(
        Func<CancellationToken, Task> startupToStable,
        Func<int, CancellationToken, Task> openCloseTransientWindows,
        Func<CancellationToken, Task> playbackAndVisualizer)
    {
        return
        [
            new("startup-to-stable", startupToStable),
            new("idle-30-seconds", token => Task.Delay(TimeSpan.FromSeconds(30), token)),
            new("open-close-windows-20-cycles", token => openCloseTransientWindows(20, token)),
            new("playback-taskbar-visualizer", playbackAndVisualizer)
        ];
    }
}
