using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;
using System.Collections.ObjectModel;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

#region ManageLibraryViewModel

public partial class ManageLibraryWindowViewModel : ObservableObject
{
    #region Dependencies & Lifetime

    private readonly IFolderPickerService _folderPickerService;
    private readonly IFileDialogService _fileDialogService;
    private readonly ISettingsService _settingsService;
    private readonly ILibraryService _libraryService;

    public ManageLibraryWindowModel WindowModel { get; }

    #endregion

    #region Public Collections

    public ObservableCollection<string> MusicLibraryFolders =>
        _settingsService.Current.MusicLibraryFolders;

    public ObservableCollection<string> ExcludedLibraryPaths =>
        _settingsService.Current.ExcludedLibraryPaths;

    #endregion

    #region Constructor & Initialization

    public ManageLibraryWindowViewModel(
        IFolderPickerService folderPickerService,
        IFileDialogService fileDialogService,
        ISettingsService settingsService,
        ILibraryService libraryService,
        ManageLibraryWindowModel windowModel)
    {
        _folderPickerService = folderPickerService;
        _fileDialogService = fileDialogService;
        _settingsService = settingsService;
        _libraryService = libraryService;
        WindowModel = windowModel;
    }

    #endregion

    #region Folder Management Commands

    [RelayCommand]
    private void AddFolder()
    {
        var folder =
            _folderPickerService.PickFolder(
                "Selecciona una carpeta para agregar a la biblioteca de música");

        if (WindowModel.CanAddPath(folder, MusicLibraryFolders, out string normalizedFolder))
        {
            MusicLibraryFolders.Add(normalizedFolder);
            _settingsService.Save();
            _ = _libraryService.ScanLibraryAsync();
        }
    }

    [RelayCommand]
    private void RemoveFolder(
        string folder)
    {
        if (!string.IsNullOrEmpty(folder))
        {
            MusicLibraryFolders.Remove(folder);
            _settingsService.Save();
            _libraryService.CleanAndRefreshLibrary();
        }
    }

    #endregion

    #region Exclusion Management Commands

    [RelayCommand]
    private void AddFolderExclusion()
    {
        var folder =
            _folderPickerService.PickFolder(
                "Selecciona una carpeta para excluir de la biblioteca");

        if (WindowModel.CanAddPath(folder, ExcludedLibraryPaths, out string normalizedFolder))
        {
            ExcludedLibraryPaths.Add(normalizedFolder);
            _settingsService.Save();
            _libraryService.CleanAndRefreshLibrary();
        }
    }

    [RelayCommand]
    private void AddFileExclusion()
    {
        var file =
            _fileDialogService.OpenFile(
                "Selecciona un archivo para excluir de la biblioteca",
                "Archivos de Audio (*.mp3;*.m4a;*.flac;*.wav;*.wma)|*.mp3;*.m4a;*.flac;*.wav;*.wma|Todos los archivos (*.*)|*.*");

        if (WindowModel.CanAddPath(file, ExcludedLibraryPaths, out string normalizedFile))
        {
            ExcludedLibraryPaths.Add(normalizedFile);
            _settingsService.Save();
            _libraryService.CleanAndRefreshLibrary();
        }
    }

    [RelayCommand]
    private void RemoveExclusion(
        string exclusion)
    {
        if (!string.IsNullOrEmpty(exclusion))
        {
            ExcludedLibraryPaths.Remove(exclusion);
            _settingsService.Save();
            _ = _libraryService.ScanLibraryAsync();
        }
    }

    #endregion
}

#endregion
