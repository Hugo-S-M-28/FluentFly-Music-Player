using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class MediaFlyoutPageViewModel : SettingsPageViewModel
{
    public MediaFlyoutPageViewModel(SettingsWindowViewModel shell) : base(shell)
    {
    }

    public string DurationText
    {
        get => Settings.Duration.ToString();
        set
        {
            if (int.TryParse(value, out var result))
            {
                Settings.Duration = result switch
                {
                    > 10000 => 10000,
                    < 0 => 0,
                    _ => result
                };
            }
            else
            {
                Settings.Duration = 3000;
            }

            OnPropertyChanged();
        }
    }
}
