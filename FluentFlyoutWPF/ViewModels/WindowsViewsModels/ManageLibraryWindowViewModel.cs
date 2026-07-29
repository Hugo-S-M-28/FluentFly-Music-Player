using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

public partial class ManageLibraryWindowViewModel : ObservableObject
{
    private readonly IFolderPickerService _folderPickerService;
    private readonly IFileDialogService _fileDialogService;
    private readonly ISettingsService _settingsService;
    private readonly ILibraryService _libraryService;

    public ObservableCollection<string> MusicLibraryFolders => _settingsService.Current.MusicLibraryFolders;
    public ObservableCollection<string> ExcludedLibraryPaths => _settingsService.Current.ExcludedLibraryPaths;

    public ManageLibraryWindowViewModel(
        IFolderPickerService folderPickerService,
        IFileDialogService fileDialogService,
        ISettingsService settingsService,
        ILibraryService libraryService)
    {
        _folderPickerService = folderPickerService;
        _fileDialogService = fileDialogService;
        _settingsService = settingsService;
        _libraryService = libraryService;
    }

    [RelayCommand]
    private void AddFolder()
    {
        var folder = _folderPickerService.PickFolder("Selecciona una carpeta para agregar a la biblioteca de música");
        if (!string.IsNullOrWhiteSpace(folder) && !MusicLibraryFolders.Contains(folder))
        {
            MusicLibraryFolders.Add(folder);
            _settingsService.Save();
            _ = _libraryService.ScanLibraryAsync();
        }
    }

    [RelayCommand]
    private void RemoveFolder(string folder)
    {
        if (!string.IsNullOrEmpty(folder))
        {
            MusicLibraryFolders.Remove(folder);
            _settingsService.Save();
            _libraryService.CleanAndRefreshLibrary();
        }
    }

    [RelayCommand]
    private void AddFolderExclusion()
    {
        var folder = _folderPickerService.PickFolder("Selecciona una carpeta para excluir de la biblioteca");
        if (!string.IsNullOrWhiteSpace(folder) && !ExcludedLibraryPaths.Contains(folder))
        {
            ExcludedLibraryPaths.Add(folder);
            _settingsService.Save();
            _libraryService.CleanAndRefreshLibrary();
        }
    }

    [RelayCommand]
    private void AddFileExclusion()
    {
        var file = _fileDialogService.OpenFile(
            "Selecciona un archivo para excluir de la biblioteca",
            "Archivos de Audio (*.mp3;*.m4a;*.flac;*.wav;*.wma)|*.mp3;*.m4a;*.flac;*.wav;*.wma|Todos los archivos (*.*)|*.*");

        if (!string.IsNullOrWhiteSpace(file) && !ExcludedLibraryPaths.Contains(file))
        {
            ExcludedLibraryPaths.Add(file);
            _settingsService.Save();
            _libraryService.CleanAndRefreshLibrary();
        }
    }

    [RelayCommand]
    private void RemoveExclusion(string exclusion)
    {
        if (!string.IsNullOrEmpty(exclusion))
        {
            ExcludedLibraryPaths.Remove(exclusion);
            _settingsService.Save();
            _ = _libraryService.ScanLibraryAsync();
        }
    }

    [RelayCommand]
    private void CloseWindow(object? windowObj)
    {
        if (windowObj is Window window)
        {
            window.Close();
        }
    }
}

// Alias for backwards compatibility during migration
public class ManageLibraryViewModel : ManageLibraryWindowViewModel
{
    public ManageLibraryViewModel(
        IFolderPickerService folderPickerService,
        IFileDialogService fileDialogService,
        ISettingsService settingsService,
        ILibraryService libraryService)
        : base(folderPickerService, fileDialogService, settingsService, libraryService)
    {
    }
}
