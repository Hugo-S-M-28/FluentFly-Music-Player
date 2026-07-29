using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class NextUpPageViewModel : SettingsPageViewModel
{
    public NextUpPageViewModel(SettingsWindowViewModel shell) : base(shell)
    {
    }

    public string NextUpDurationText
    {
        get => Settings.NextUpDuration.ToString();
        set
        {
            if (int.TryParse(value, out var result))
            {
                Settings.NextUpDuration = result switch
                {
                    > 10000 => 10000,
                    < 0 => 0,
                    _ => result
                };
            }
            else
            {
                Settings.NextUpDuration = 2000;
            }

            OnPropertyChanged();
        }
    }
}
