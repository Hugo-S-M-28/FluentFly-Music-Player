using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Text.Json;
using FluentFlyout.Classes;
using Xunit;

namespace FluentFlyout.Tests;

public class LocalizationCoverageTests
{
    private static readonly string[] InvariantKeys =
    [
        "AnimationSpeed_05x",
        "AnimationSpeed_15x",
        "AnimationSpeed_1x",
        "AnimationSpeed_2x",
        "AnimationSpeed_3x",
        "AppLanguageDescriptionLink",
        "App_ProductName",
        "Edit_ErrorTitle",
        "Edit_GenrePlaceholder",
        "Edit_ShiftLyrics_Backward",
        "Edit_ShiftLyrics_Forward",
        "General_No",
        "General_Separator",
        "License_Error",
        "LogViewer_FilterDebug",
        "LogViewer_FilterError",
        "LogViewer_FilterInfo",
        "LogViewer_FilterTrace",
        "LogViewer_FilterWarn",
        "MillisecondsUnit",
        "Playlist_DurationHoursMinutesFormat",
        "Playlist_DurationMinutesSecondsFormat",
        "PixelsUnit",
    ];
    [Fact]
    public void BaseAndEnglishDictionaries_ContainCriticalLocalizationKeys()
    {
        var spanish = LoadDictionary("Dictionary-es.xaml");
        var english = LoadDictionary("Dictionary-en-US.xaml");

        string[] requiredKeys =
        [
            "App_ProductName",
            "License_Processing",
            "License_Success",
            "License_PurchaseFailed",
            "License_Error",
            "Queue_ChangesSaved",
            "Queue_PlaylistLoaded",
            "Queue_Cleared",
            "Queue_TrackRemoved",
            "Queue_TracksRemoved",
            "Track_UnknownAlbum",
            "Track_UnknownArtist",
            "NowPlaying_NoTrack",
            "NowPlaying_SelectTrack",
            "ExternalHome_Title",
            "ExternalHome_Description",
            "ExternalHome_Applications",
            "ExternalHome_AutomaticControl",
            "ExternalHome_RecommendedApps",
            "ExternalHome_Refresh",
            "ExternalHome_EmptyTitle",
            "ExternalHome_EmptyDescription",
            "ExternalHome_LoadError",
            "Playlist_SummarySingleFormat",
            "Playlist_SummaryPluralFormat",
            "Playlist_DurationHoursMinutesFormat",
            "Playlist_DurationMinutesSecondsFormat",
            "Lib_NoSongsForLetterFormat",
            "Lib_NoAlbumsForLetterFormat",
            "Lib_NoArtistsForLetterFormat",
        ];

        foreach (var key in requiredKeys)
        {
            Assert.True(spanish.ContainsKey(key), $"Missing Spanish localization key: {key}");
            Assert.True(english.ContainsKey(key), $"Missing English localization key: {key}");
        }
    }

    [Fact]
    public void EveryLocalizationDictionary_MatchesEnglishKeysAndFormatPlaceholders()
    {
        var english = LoadDictionary("Dictionary-en-US.xaml");
        string[] englishKeys = english.Keys
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        foreach (string path in Directory.EnumerateFiles(
                     GetLocalizationDirectory(),
                     "Dictionary-*.xaml",
                     SearchOption.TopDirectoryOnly))
        {
            string fileName = Path.GetFileName(path);
            var localized = LoadDictionary(fileName);
            string[] localizedKeys = localized.Keys
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(englishKeys, localizedKeys);

            foreach (string key in englishKeys)
            {
                Assert.False(
                    string.IsNullOrWhiteSpace(localized[key]),
                    $"{fileName} contains an empty value for {key}.");
                Assert.Equal(
                    GetFormatPlaceholders(english[key]),
                    GetFormatPlaceholders(localized[key]));
            }
        }
    }

    [Fact]
    public void LocalizationUpdateSource_MatchesGeneratedDictionaries()
    {
        string repositoryRoot = GetRepositoryRoot();
        string script = File.ReadAllText(
            Path.Combine(repositoryRoot, "tools", "Sync-Localization.ps1"));
        Match keysBlock = Regex.Match(
            script,
            @"\$keys\s*=\s*@\((?<body>.*?)\)",
            RegexOptions.Singleline);

        Assert.True(keysBlock.Success, "Could not find the localization key list.");

        string[] keys = Regex.Matches(keysBlock.Groups["body"].Value, @"""([^""]+)""")
            .Select(match => match.Groups[1].Value)
            .ToArray();
        using JsonDocument updates = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(repositoryRoot, "tools", "LocalizationUpdates.json")));

        string[] expectedLocales = Directory
            .EnumerateFiles(GetLocalizationDirectory(), "Dictionary-*.xaml")
            .Select(Path.GetFileNameWithoutExtension)
            .Select(fileName => fileName!["Dictionary-".Length..])
            .Where(locale => locale is not "en-US" and not "es")
            .OrderBy(locale => locale, StringComparer.Ordinal)
            .ToArray();
        string[] updateLocales = updates.RootElement
            .EnumerateObject()
            .Select(locale => locale.Name)
            .OrderBy(locale => locale, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(expectedLocales, updateLocales);

        foreach (JsonProperty locale in updates.RootElement.EnumerateObject())
        {
            JsonElement[] values = locale.Value.EnumerateArray().ToArray();
            Assert.Equal(keys.Length, values.Length);

            var dictionary = LoadDictionary($"Dictionary-{locale.Name}.xaml");
            for (int index = 0; index < keys.Length; index++)
            {
                Assert.Equal(values[index].GetString(), dictionary[keys[index]]);
            }
        }
    }

    [Fact]
    public void DiagnosticResources_DoNotRetainEnglishFallbackText()
    {
        var english = LoadDictionary("Dictionary-en-US.xaml");
        string[] representativeKeys =
        [
            "DevMode_Description",
            "LogViewer_ClearConfirmMessage",
            "Diagnostics_ExportErrorMessage",
        ];

        foreach (string path in Directory.EnumerateFiles(
                     GetLocalizationDirectory(),
                     "Dictionary-*.xaml",
                     SearchOption.TopDirectoryOnly)
                 .Where(path => Path.GetFileName(path)
                     is not "Dictionary-en-US.xaml"
                     and not "Dictionary-es.xaml"))
        {
            var localized = LoadDictionary(Path.GetFileName(path));
            foreach (string key in representativeKeys)
            {
                Assert.NotEqual(english[key], localized[key]);
            }
        }
    }

    [Fact]
    public void EnglishDictionary_DoesNotInheritSpanishValues_OutsideInvariantKeys()
    {
        var spanish = LoadDictionary("Dictionary-es.xaml");
        var english = LoadDictionary("Dictionary-en-US.xaml");

        var inherited = english
            .Where(entry => spanish.TryGetValue(entry.Key, out var spanishValue)
                && entry.Value == spanishValue
                && !InvariantKeys.Contains(entry.Key, StringComparer.Ordinal))
            .Select(entry => entry.Key)
            .ToList();

        Assert.Empty(inherited);
    }

#if DEBUG
    [Fact]
    public void DebugHighlighting_FlagsMissingOrInheritedSpanishTranslations()
    {
        var spanish = new Dictionary<string, string>
        {
            ["License_Processing"] = "Procesando...",
            ["Queue_ChangesSaved"] = "Cambios en la cola",
        };

        var inheritedCurrent = new Dictionary<string, string>
        {
            ["License_Processing"] = "Procesando..."
        };

        Assert.True(LocalizationManager.ShouldHighlightMissingTranslation("License_Processing", "en-US", inheritedCurrent, spanish));
        Assert.True(LocalizationManager.ShouldHighlightMissingTranslation("Queue_ChangesSaved", "en-US", inheritedCurrent, spanish));
        Assert.False(LocalizationManager.ShouldHighlightMissingTranslation("App_ProductName", "en-US", new Dictionary<string, string>(), new Dictionary<string, string> { ["App_ProductName"] = "FluentFlyout" }));
        Assert.False(LocalizationManager.ShouldHighlightMissingTranslation("Color_Grey", "fr", new Dictionary<string, string> { ["Color_Grey"] = "Gris" }, new Dictionary<string, string> { ["Color_Grey"] = "Gris" }));
        Assert.False(LocalizationManager.ShouldHighlightMissingTranslation("SystemSettingsTitle", "pt-BR", new Dictionary<string, string> { ["SystemSettingsTitle"] = "Sistema" }, new Dictionary<string, string> { ["SystemSettingsTitle"] = "Sistema" }));
        Assert.False(LocalizationManager.ShouldHighlightMissingTranslation("TaskbarVisualizerStereoModeTitle", "pt-PT", new Dictionary<string, string> { ["TaskbarVisualizerStereoModeTitle"] = "Modo estéreo" }, new Dictionary<string, string> { ["TaskbarVisualizerStereoModeTitle"] = "Modo estéreo" }));
        Assert.False(LocalizationManager.ShouldHighlightMissingTranslation("Edit_ArtistLabel", "it", new Dictionary<string, string> { ["Edit_ArtistLabel"] = "Artista" }, new Dictionary<string, string> { ["Edit_ArtistLabel"] = "Artista" }));
    }
#endif

    private static Dictionary<string, string> LoadDictionary(string fileName)
    {
        var document = XDocument.Load(Path.Combine(GetLocalizationDirectory(), fileName));
        return document.Root?
            .Elements()
            .Where(element => element.Name.LocalName.EndsWith("String", StringComparison.Ordinal))
            .Select(element => new
            {
                Key = element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "Key")?.Value,
                Value = element.Value
            })
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Key))
            .ToDictionary(entry => entry.Key!, entry => entry.Value)
            ?? [];
    }

    private static string[] GetFormatPlaceholders(string value)
        => Regex.Matches(value, @"\{\d+(?::[^}]*)?\}")
            .Select(match => match.Value)
            .OrderBy(placeholder => placeholder, StringComparer.Ordinal)
            .ToArray();

    private static string GetLocalizationDirectory()
        => Path.Combine(
            GetRepositoryRoot(),
            "FluentFlyoutWPF",
            "Resources",
            "Localization");

    private static string GetRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current != null && !File.Exists(Path.Combine(current.FullName, "FluentFlyout.sln")))
        {
            current = current.Parent;
        }

        if (current == null)
        {
            throw new DirectoryNotFoundException("Could not locate FluentFlyout.sln");
        }

        return current.FullName;
    }
}
