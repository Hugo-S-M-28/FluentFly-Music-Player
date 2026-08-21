using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using System;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

#region Settings Page Base ViewModel

public abstract class SettingsPageViewModel : ObservableObject, IDisposable
{
    #region Constructor & State

    protected SettingsPageViewModel(
        SettingsWindowViewModel shell)
    {
        Shell = shell;
    }

    public SettingsWindowViewModel Shell { get; }

    public UserSettings Settings =>
        Shell.Settings;

    #endregion

    #region Disposal

    public virtual void Dispose()
    {
        GC.SuppressFinalize(this);
    }

    #endregion
}

#endregion
