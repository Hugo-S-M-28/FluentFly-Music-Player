using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class TaskbarWidgetPageViewModel : SettingsPageViewModel
{
    public TaskbarWidgetPageViewModel(SettingsWindowViewModel shell) : base(shell)
    {
    }

    public string TaskbarWidgetManualPaddingText
    {
        get => Settings.TaskbarWidgetManualPadding.ToString();
        set
        {
            if (int.TryParse(value, out var result))
            {
                Settings.TaskbarWidgetManualPadding = result switch
                {
                    > 9999 => 9999,
                    < -9999 => -9999,
                    _ => result
                };
            }
            else
            {
                Settings.TaskbarWidgetManualPadding = 0;
            }

            OnPropertyChanged();
        }
    }
}
