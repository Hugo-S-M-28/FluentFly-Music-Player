using System;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class LockKeysPageViewModel : SettingsPageViewModel
{
    public LockKeysPageModel PageModel { get; }

    public LockKeysPageViewModel(SettingsWindowViewModel shell, LockKeysPageModel pageModel) : base(shell)
    {
        PageModel = pageModel;
    }

    public string LockKeysDurationText
    {
        get => Settings.LockKeysDuration.ToString();
        set
        {
            Settings.LockKeysDuration = PageModel.ValidateAndClampDuration(value, Settings.LockKeysDuration);
            OnPropertyChanged();
        }
    }
}
