using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

#region Next Up Page ViewModel

public sealed class NextUpPageViewModel : SettingsPageViewModel
{
    #region Dependencies & Constructor

    public NextUpPageModel PageModel { get; }

    public NextUpPageViewModel(
        SettingsWindowViewModel shell,
        NextUpPageModel pageModel) : base(shell)
    {
        PageModel = pageModel;
    }

    #endregion

    #region Properties & Validation

    public string NextUpDurationText
    {
        get => Settings.NextUpDuration.ToString();
        set
        {
            Settings.NextUpDuration =
                PageModel.ValidateAndClampDuration(
                    value,
                    Settings.NextUpDuration);
            OnPropertyChanged();
        }
    }

    #endregion
}

#endregion
