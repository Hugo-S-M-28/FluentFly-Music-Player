using FluentFlyoutWPF.ViewModels;

namespace FluentFlyoutWPF.Contracts;

public interface ISettingsService
{
    event EventHandler? CurrentChanged
    {
        add { }
        remove { }
    }

    UserSettings Current { get; }
    UserSettings Load(string? filePath = null) => Current;
    void Replace(UserSettings settings) =>
        throw new NotSupportedException("This settings source is read-only.");
    void Save();
    void Save(string? filePath) => Save();
    Task SaveAsync(string? filePath = null) => Task.Run(() => Save(filePath));
}
