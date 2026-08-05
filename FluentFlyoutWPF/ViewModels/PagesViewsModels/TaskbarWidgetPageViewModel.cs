using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class TaskbarWidgetPageViewModel : SettingsPageViewModel
{
    public TaskbarWidgetPageModel PageModel { get; }

    public TaskbarWidgetPageViewModel(SettingsWindowViewModel shell, TaskbarWidgetPageModel pageModel) : base(shell)
    {
        PageModel = pageModel;
    }

    public string TaskbarWidgetManualPaddingText
    {
        get => Settings.TaskbarWidgetManualPadding.ToString();
        set
        {
            Settings.TaskbarWidgetManualPadding = PageModel.ValidateAndClampManualPadding(value, Settings.TaskbarWidgetManualPadding);
            OnPropertyChanged();
        }
    }
}
