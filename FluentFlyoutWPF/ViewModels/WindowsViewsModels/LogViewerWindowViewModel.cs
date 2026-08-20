using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

public partial class LogViewerWindowViewModel : ObservableObject, IDisposable
{
    private readonly MemoryLogService _memoryLogService;
    private readonly IDialogService _dialogService;
    private readonly IUiDispatcher _uiDispatcher;
    private bool _disposed;

    [ObservableProperty]
    private bool _filterTrace = true;

    [ObservableProperty]
    private bool _filterDebug = true;

    [ObservableProperty]
    private bool _filterInfo = true;

    [ObservableProperty]
    private bool _filterWarn = true;

    [ObservableProperty]
    private bool _filterError = true;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _autoScroll = true;

    [ObservableProperty]
    private bool _isPaused;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedEntryDetails))]
    private DiagnosticLogEntry? _selectedEntry;

    public ObservableCollection<DiagnosticLogEntry> Entries { get; } = [];
    public string SelectedEntryDetails => SelectedEntry?.Details ?? string.Empty;

    public event Action? RequestScrollToBottom;
    public event Action<string>? CopyRequested;

    public LogViewerWindowModel WindowModel { get; }

    public LogViewerWindowViewModel(
        MemoryLogService memoryLogService,
        IDialogService dialogService,
        IUiDispatcher uiDispatcher,
        LogViewerWindowModel windowModel)
    {
        _memoryLogService = memoryLogService;
        _dialogService = dialogService;
        _uiDispatcher = uiDispatcher;
        WindowModel = windowModel;

        _memoryLogService.LogEntryAdded += OnLogEntryAdded;
        _memoryLogService.LogsCleared += OnLogsCleared;
        ReloadEntries();
    }

    partial void OnFilterTraceChanged(bool value) => ReloadEntries();
    partial void OnFilterDebugChanged(bool value) => ReloadEntries();
    partial void OnFilterInfoChanged(bool value) => ReloadEntries();
    partial void OnFilterWarnChanged(bool value) => ReloadEntries();
    partial void OnFilterErrorChanged(bool value) => ReloadEntries();
    partial void OnSearchTextChanged(string value) => ReloadEntries();

    private void OnLogEntryAdded(DiagnosticLogEntry entry)
    {
        RunOnDispatcher(() =>
        {
            if (!MatchesFilter(entry))
            {
                return;
            }

            if (Entries.Count >= _memoryLogService.Capacity)
            {
                Entries.RemoveAt(0);
            }

            Entries.Add(entry);
            if (AutoScroll && !IsPaused)
            {
                RequestScrollToBottom?.Invoke();
            }
        });
    }

    private void OnLogsCleared()
    {
        RunOnDispatcher(() =>
        {
            Entries.Clear();
            SelectedEntry = null;
        });
    }

    private void ReloadEntries()
    {
        void Reload()
        {
            var filtered = _memoryLogService
                .GetSnapshot()
                .Where(MatchesFilter)
                .ToArray();

            Entries.Clear();
            foreach (DiagnosticLogEntry entry in filtered)
            {
                Entries.Add(entry);
            }

            if (AutoScroll && !IsPaused && Entries.Count > 0)
            {
                RequestScrollToBottom?.Invoke();
            }
        }

        RunOnDispatcher(Reload);
    }

    internal bool MatchesFilter(DiagnosticLogEntry entry) =>
        WindowModel.MatchesFilter(entry, FilterTrace, FilterDebug, FilterInfo, FilterWarn, FilterError, SearchText);

    [RelayCommand]
    private async Task ClearLogsAsync()
    {
        bool confirmed = await _dialogService.ShowConfirmAsync(
            GetText("LogViewer_ClearConfirmTitle", "Clear live logs"),
            GetText(
                "LogViewer_ClearConfirmMessage",
                "Clear all in-memory log entries for this session? Log files on disk will not be deleted."));
        if (confirmed)
        {
            _memoryLogService.Clear();
        }
    }

    [RelayCommand]
    private void CopySelected()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        string text = WindowModel.FormatEntryForCopy(SelectedEntry);
        CopyRequested?.Invoke(text);
    }

    private void RunOnDispatcher(Action action)
    {
        _ = _uiDispatcher.InvokeAsync(action);
    }

    [RelayCommand]
    private async Task ClipboardFailureAsync()
    {
        await _dialogService.ShowErrorAsync(
            GetText("Edit_ErrorTitle", "Error"),
            GetText("LogViewer_CopyFailed", "No se pudo copiar la entrada al portapapeles."));
    }

    private static string GetText(string key, string fallback)
    {
        string? value = LocalizationManager.GetString(key);
        return string.IsNullOrWhiteSpace(value) || value == $"[{key}]"
            ? fallback
            : value;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _memoryLogService.LogEntryAdded -= OnLogEntryAdded;
        _memoryLogService.LogsCleared -= OnLogsCleared;
        GC.SuppressFinalize(this);
    }
}
