using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class NextUpPageViewModel : SettingsPageViewModel
{
    public NextUpPageModel PageModel { get; }

    public NextUpPageViewModel(SettingsWindowViewModel shell, NextUpPageModel pageModel) : base(shell)
    {
        PageModel = pageModel;
    }

    public string NextUpDurationText
    {
        get => Settings.NextUpDuration.ToString();
        set
        {
            Settings.NextUpDuration = PageModel.ValidateAndClampDuration(value, Settings.NextUpDuration);
            OnPropertyChanged();
        }
    }
}
