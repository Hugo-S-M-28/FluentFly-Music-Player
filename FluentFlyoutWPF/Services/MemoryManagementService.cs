using System;
using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Services;

#region Memory Management Service

public static class MemoryManagementService
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    /// <summary>
    /// Compacts the Large Object Heap (LOH) and performs an aggressive full garbage collection.
    /// Recommended after memory-intensive operations such as library scanning or batch processing.
    /// </summary>
    public static void CompactLargeObjectHeapAndCollect()
    {
        try
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to compact Large Object Heap");
        }
    }

    /// <summary>
    /// Releases unused physical memory pages back to the Windows OS kernel.
    /// </summary>
    public static void TrimProcessWorkingSet()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            using var currentProcess = Process.GetCurrentProcess();
            EmptyWorkingSet(currentProcess.Handle);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Failed to trim process working set");
        }
    }

    /// <summary>
    /// Runs a comprehensive memory optimization asynchronously in the background.
    /// </summary>
    public static Task OptimizeMemoryAsync(bool compactLoh = true, bool trimWorkingSet = true)
    {
        return Task.Run(() =>
        {
            if (compactLoh)
            {
                CompactLargeObjectHeapAndCollect();
            }

            if (trimWorkingSet)
            {
                TrimProcessWorkingSet();
            }
        });
    }
}

#endregion
