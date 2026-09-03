using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Xml.Serialization;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using Wpf.Ui.Controls;
using Xunit;

namespace FluentFlyout.Tests;

public class ManageLibraryWindowViewModelTests
{
    private sealed class FakeFolderPickerService : IFolderPickerService
    {
        public string? PickedFolder { get; set; }
        public string? PickFolder(string description = "") => PickedFolder;
    }

    private sealed class FakeFileDialogService : IFileDialogService
    {
        public string? OpenFile(string title, string filter) => null;
        public string? SaveFile(string title, string filter, string defaultFileName = "") => null;
    }

    private sealed class FakeSettingsService(UserSettings settings) : ISettingsService
    {
        public UserSettings Current { get; } = settings;
        public int SaveCount { get; private set; }
        public void Save() => SaveCount++;
        public void Reset() { }
    }

    private sealed class FakeLibraryService : ILibraryService
    {
        public List<TrackModel> TracksList { get; } = new();
        public IReadOnlyList<TrackModel> Tracks => TracksList;
        public IReadOnlyList<LibraryAlbum> Albums => Array.Empty<LibraryAlbum>();
        public IReadOnlyList<LibraryArtist> Artists => Array.Empty<LibraryArtist>();

        public int CleanAndRefreshCount { get; private set; }
        public int ScanLibraryCount { get; private set; }

        public event EventHandler<TrackModel>? TrackMetadataUpdated { add { } remove { } }
        public event EventHandler<TrackModel>? TrackLyricsUpdated { add { } remove { } }
        public event EventHandler<TrackModel>? TrackPlayCountUpdated { add { } remove { } }

        public Task InitializeAsync() => Task.CompletedTask;
        public void CleanAndRefreshLibrary() => CleanAndRefreshCount++;
        public Task ScanLibraryAsync()
        {
            ScanLibraryCount++;
            return Task.CompletedTask;
        }

        public TrackModel ExtractMetadata(string filePath) => new() { FilePath = filePath };
        public void RecordPlayback(TrackModel track) { }
        public BitmapImage? GetAlbumArt(TrackModel? track, int decodeWidth = 0) => null;
        public Task<bool> RemoveTrackAsync(TrackModel track) => Task.FromResult(true);
    }

    [Fact]
    public void ManageLibraryViewModel_InitializesMonitoredFolders_WithCorrectHiddenState()
    {
        var settings = new UserSettings();
        settings.MusicLibraryFolders.Add(@"C:\Music\Folder1");
        settings.MusicLibraryFolders.Add(@"C:\Music\Folder2");
        settings.HiddenMusicLibraryFolders.Add(@"C:\Music\Folder2");

        var settingsService = new FakeSettingsService(settings);
        var libraryService = new FakeLibraryService();
        var vm = new ManageLibraryWindowViewModel(
            new FakeFolderPickerService(),
            new FakeFileDialogService(),
            settingsService,
            libraryService,
            new ManageLibraryWindowModel());

        Assert.Equal(2, vm.MonitoredFolders.Count);

        var item1 = vm.MonitoredFolders[0];
        Assert.Equal(@"C:\Music\Folder1", item1.Path);
        Assert.False(item1.IsHidden);
        Assert.Equal(SymbolRegular.Eye24, item1.VisibilitySymbol);
        Assert.Equal(1.0, item1.ItemOpacity);

        var item2 = vm.MonitoredFolders[1];
        Assert.Equal(@"C:\Music\Folder2", item2.Path);
        Assert.True(item2.IsHidden);
        Assert.Equal(SymbolRegular.EyeOff24, item2.VisibilitySymbol);
        Assert.Equal(0.55, item2.ItemOpacity);
    }

    [Fact]
    public void ToggleHideFolderCommand_TogglesState_UpdatesSettings_AndRefreshesLibrary()
    {
        var settings = new UserSettings();
        settings.MusicLibraryFolders.Add(@"C:\Music\Folder1");

        var settingsService = new FakeSettingsService(settings);
        var libraryService = new FakeLibraryService();
        var vm = new ManageLibraryWindowViewModel(
            new FakeFolderPickerService(),
            new FakeFileDialogService(),
            settingsService,
            libraryService,
            new ManageLibraryWindowModel());

        var item = vm.MonitoredFolders[0];

        // 1. Hide the folder
        vm.ToggleHideFolderCommand.Execute(item);

        Assert.True(item.IsHidden);
        Assert.Equal(SymbolRegular.EyeOff24, item.VisibilitySymbol);
        Assert.Equal(0.55, item.ItemOpacity);
        Assert.Contains(@"C:\Music\Folder1", settings.HiddenMusicLibraryFolders);
        Assert.True(settingsService.SaveCount > 0);
        Assert.Equal(1, libraryService.CleanAndRefreshCount);

        // 2. Show the folder again
        vm.ToggleHideFolderCommand.Execute(item);

        Assert.False(item.IsHidden);
        Assert.Equal(SymbolRegular.Eye24, item.VisibilitySymbol);
        Assert.Equal(1.0, item.ItemOpacity);
        Assert.DoesNotContain(@"C:\Music\Folder1", settings.HiddenMusicLibraryFolders);
        Assert.Equal(1, libraryService.ScanLibraryCount);
    }

    [Fact]
    public void RemoveFolderCommand_RemovesFromAllCollections()
    {
        var settings = new UserSettings();
        settings.MusicLibraryFolders.Add(@"C:\Music\Folder1");
        settings.HiddenMusicLibraryFolders.Add(@"C:\Music\Folder1");

        var settingsService = new FakeSettingsService(settings);
        var libraryService = new FakeLibraryService();
        var vm = new ManageLibraryWindowViewModel(
            new FakeFolderPickerService(),
            new FakeFileDialogService(),
            settingsService,
            libraryService,
            new ManageLibraryWindowModel());

        var item = vm.MonitoredFolders[0];
        vm.RemoveFolderCommand.Execute(item);

        Assert.Empty(vm.MonitoredFolders);
        Assert.Empty(settings.MusicLibraryFolders);
        Assert.Empty(settings.HiddenMusicLibraryFolders);
        Assert.Equal(1, libraryService.CleanAndRefreshCount);
    }

    [Fact]
    public void AddFolderCommand_AddsToMonitoredFolders_AsVisible()
    {
        var settings = new UserSettings();
        var folderPicker = new FakeFolderPickerService { PickedFolder = @"C:\Music\NewFolder" };
        var settingsService = new FakeSettingsService(settings);
        var libraryService = new FakeLibraryService();
        var vm = new ManageLibraryWindowViewModel(
            folderPicker,
            new FakeFileDialogService(),
            settingsService,
            libraryService,
            new ManageLibraryWindowModel());

        vm.AddFolderCommand.Execute(null);

        Assert.Single(vm.MonitoredFolders);
        Assert.Equal(@"C:\Music\NewFolder", vm.MonitoredFolders[0].Path);
        Assert.False(vm.MonitoredFolders[0].IsHidden);
        Assert.Equal(1, libraryService.ScanLibraryCount);
    }

    [Fact]
    public void UserSettings_HiddenMusicLibraryFolders_SerializesAndDeserializes()
    {
        var settings = new UserSettings();
        settings.MusicLibraryFolders.Add(@"C:\Music\Main");
        settings.HiddenMusicLibraryFolders.Add(@"C:\Music\Main");

        var serializer = new XmlSerializer(typeof(UserSettings));
        using var writer = new StringWriter();
        serializer.Serialize(writer, settings);
        string xml = writer.ToString();

        using var reader = new StringReader(xml);
        var deserialized = (UserSettings)serializer.Deserialize(reader)!;
        deserialized.CompleteInitialization();

        Assert.Contains(@"C:\Music\Main", deserialized.HiddenMusicLibraryFolders);
    }
}
