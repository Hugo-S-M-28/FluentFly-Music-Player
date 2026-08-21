using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

#region Media Flyout Page ViewModel

public sealed class MediaFlyoutPageViewModel : SettingsPageViewModel
{
    #region Dependencies & Constructor

    public MediaFlyoutPageModel PageModel { get; }

    public MediaFlyoutPageViewModel(
        SettingsWindowViewModel shell,
        MediaFlyoutPageModel pageModel) : base(shell)
    {
        PageModel = pageModel;
    }

    #endregion

    #region Properties & Validation

    public string DurationText
    {
        get => Settings.Duration.ToString();
        set
        {
            Settings.Duration =
                PageModel.ValidateAndClampDuration(
                    value,
                    Settings.Duration);
            OnPropertyChanged();
        }
    }

    #endregion
}

#endregion
