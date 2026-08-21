using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

#region Lock Keys Page ViewModel

public sealed class LockKeysPageViewModel : SettingsPageViewModel
{
    #region Dependencies & Constructor

    public LockKeysPageModel PageModel { get; }

    public LockKeysPageViewModel(
        SettingsWindowViewModel shell,
        LockKeysPageModel pageModel) : base(shell)
    {
        PageModel = pageModel;
    }

    #endregion

    #region Properties & Validation

    public string LockKeysDurationText
    {
        get => Settings.LockKeysDuration.ToString();
        set
        {
            Settings.LockKeysDuration =
                PageModel.ValidateAndClampDuration(
                    value,
                    Settings.LockKeysDuration);
            OnPropertyChanged();
        }
    }

    #endregion
}

#endregion
