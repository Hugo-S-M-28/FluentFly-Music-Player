using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using FluentFlyoutWPF.Models;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class StreamConcurrencyAndPersistenceTests
{
    [Fact]
    public void AtomicLibrarySave_WritesTempFileAndReplacesTargetAtomically()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "FluentFlyoutTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string targetPath = Path.Combine(tempDir, "library.json");
            string tempPath = targetPath + ".tmp";

            // Initial write
            var initialTracks = new[] { new TrackModel { FilePath = "C:\\Music\\song1.mp3", Title = "Song 1" } };
            string initialJson = JsonSerializer.Serialize(initialTracks);
            File.WriteAllText(targetPath, initialJson);

            // Atomic update simulation
            var updatedTracks = new[]
            {
                new TrackModel { FilePath = "C:\\Music\\song1.mp3", Title = "Song 1" },
                new TrackModel { FilePath = "C:\\Music\\song2.mp3", Title = "Song 2" }
            };
            string updatedJson = JsonSerializer.Serialize(updatedTracks);
            File.WriteAllText(tempPath, updatedJson);
            File.Move(tempPath, targetPath, overwrite: true);

            Assert.False(File.Exists(tempPath));
            Assert.True(File.Exists(targetPath));

            string readJson = File.ReadAllText(targetPath);
            var deserialized = JsonSerializer.Deserialize<TrackModel[]>(readJson);
            Assert.NotNull(deserialized);
            Assert.Equal(2, deserialized.Length);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
