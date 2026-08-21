using FluentFlyoutWPF.ViewModels;
using System;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Contracts;

#region Settings Service Contract

public interface ISettingsService
{
    #region Settings Change Events

    event EventHandler? CurrentChanged
    {
        add { }
        remove { }
    }

    #endregion

    #region Settings Instance Access

    UserSettings Current { get; }

    #endregion

    #region Load, Replace & Persistence Operations

    UserSettings Load(string? filePath = null) => Current;

    void Replace(UserSettings settings) =>
        throw new NotSupportedException("This settings source is read-only.");

    void Save();
    void Save(string? filePath) => Save();
    Task SaveAsync(string? filePath = null) => Task.Run(() => Save(filePath));

    #endregion
}

#endregion
