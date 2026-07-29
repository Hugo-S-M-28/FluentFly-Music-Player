using CommunityToolkit.Mvvm.ComponentModel;
using System;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public abstract class SettingsPageViewModel : ObservableObject, IDisposable
{
    protected SettingsPageViewModel(SettingsWindowViewModel shell)
    {
        Shell = shell;
    }

    public SettingsWindowViewModel Shell { get; }
    public UserSettings Settings => Shell.Settings;

    public virtual void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}
