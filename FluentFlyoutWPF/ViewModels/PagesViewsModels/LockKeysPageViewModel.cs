using System;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class LockKeysPageViewModel : SettingsPageViewModel
{
    public LockKeysPageViewModel(SettingsWindowViewModel shell) : base(shell)
    {
    }

    public string LockKeysDurationText
    {
        get => Settings.LockKeysDuration.ToString();
        set
        {
            Settings.LockKeysDuration = int.TryParse(value, out int result)
                ? Math.Clamp(result, 0, 10000)
                : 2000;
            OnPropertyChanged();
        }
    }
}
