using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

#region Taskbar Widget Page ViewModel

public sealed class TaskbarWidgetPageViewModel : SettingsPageViewModel
{
    #region Dependencies & Constructor

    public TaskbarWidgetPageModel PageModel { get; }

    public TaskbarWidgetPageViewModel(
        SettingsWindowViewModel shell,
        TaskbarWidgetPageModel pageModel) : base(shell)
    {
        PageModel = pageModel;
    }

    #endregion

    #region Properties & Validation

    public string TaskbarWidgetManualPaddingText
    {
        get => Settings.TaskbarWidgetManualPadding.ToString();
        set
        {
            Settings.TaskbarWidgetManualPadding =
                PageModel.ValidateAndClampManualPadding(
                    value,
                    Settings.TaskbarWidgetManualPadding);
            OnPropertyChanged();
        }
    }

    #endregion
}

#endregion
