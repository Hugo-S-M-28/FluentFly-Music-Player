using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.Helpers.Utils;
using System.IO;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace FluentFlyoutWPF.Services;

public sealed class SettingsService : ISettingsService
{
    #region Settings File Persistence Dependencies & Initialization Lifecycle

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly object _fileLock = new();
    private readonly string _defaultPath;

    public SettingsService()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FluentFlyout",
            "settings.xml"))
    {
    }

    public SettingsService(string defaultPath, UserSettings? initialSettings = null)
    {
        _defaultPath = defaultPath;
        Current = initialSettings ?? new UserSettings();
    }

    #endregion

    #region Settings State & Change Events

    public UserSettings Current { get; private set; }
    public event EventHandler? CurrentChanged;

    public void Replace(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (ReferenceEquals(Current, settings))
        {
            return;
        }

        Current = settings;
        CurrentChanged?.Invoke(this, EventArgs.Empty);
    }

    #endregion

    #region Deserialization & Loading Engine

    public UserSettings Load(string? filePath = null)
    {
        filePath ??= _defaultPath;
        string backupPath = filePath + ".bak";

        lock (_fileLock)
        {
            if (TryDeserialize(filePath, out UserSettings? settings) ||
                TryDeserialize(backupPath, out settings))
            {
                Replace(settings!);
                return Current;
            }

            var defaults = new UserSettings();
            defaults.CompleteInitialization(ResolveDefaultLibraryFolders());
            Replace(defaults);
            return Current;
        }
    }

    private static bool TryDeserialize(string path, out UserSettings? settings)
    {
        settings = null;
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            using var reader = new StreamReader(path);
            var serializer = new XmlSerializer(typeof(UserSettings));
            settings = serializer.Deserialize(reader) as UserSettings;
            settings?.CompleteInitialization(ResolveDefaultLibraryFolders());
            return settings is not null;
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to load settings from {0}.", path);
            return false;
        }
    }

    #endregion

    #region Serialization & Atomic Persistence

    public void Save() => Save(null);

    public Task SaveAsync(string? filePath = null) => Task.Run(() => Save(filePath));

    public void Save(string? filePath)
    {
        filePath ??= _defaultPath;
        string tempPath = filePath + ".tmp";
        string backupPath = filePath + ".bak";

        try
        {
            lock (_fileLock)
            {
                string? directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using (var writer = new StreamWriter(tempPath, false))
                {
                    var serializer = new XmlSerializer(typeof(UserSettings));
                    serializer.Serialize(writer, Current);
                }

                var tempFile = new FileInfo(tempPath);
                if (tempFile.Length == 0)
                {
                    Logger.Error("Temp settings file is empty; preserving the current settings file.");
                    return;
                }

                XDocument.Load(tempPath);
                if (File.Exists(filePath))
                {
                    File.Replace(tempPath, filePath, backupPath, true);
                }
                else
                {
                    File.Move(tempPath, filePath, true);
                }
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error(ex, "No permission to write settings.");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to save settings.");
        }
        finally
        {
            TryDeleteTemporaryFile(tempPath);
        }
    }

    #endregion

    #region Default Library Path Resolution & Cleanup

    private static void TryDeleteTemporaryFile(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to delete temporary settings file.");
        }
    }

    private static IReadOnlyList<string> ResolveDefaultLibraryFolders()
    {
        var folders = new List<string>();
        string myMusicFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        bool usesStandardUserMusicFolder =
            !string.IsNullOrWhiteSpace(myMusicFolder) &&
            EnvironmentPathResolver.RefersToSamePath(
                myMusicFolder,
                EnvironmentPathResolver.UserMusicPath);

        if (!string.IsNullOrWhiteSpace(myMusicFolder) &&
            !usesStandardUserMusicFolder &&
            Directory.Exists(myMusicFolder))
        {
            folders.Add(myMusicFolder);
        }
        else
        {
            folders.Add(EnvironmentPathResolver.UserMusicPath);
        }

        if (EnvironmentPathResolver.TryResolve(
                EnvironmentPathResolver.PublicMusicPath,
                out string publicMusic) &&
            Directory.Exists(publicMusic))
        {
            folders.Add(EnvironmentPathResolver.PublicMusicPath);
        }

        return folders;
    }

    #endregion
}
