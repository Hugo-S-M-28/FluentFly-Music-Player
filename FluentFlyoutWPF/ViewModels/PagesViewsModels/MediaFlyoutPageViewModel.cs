using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class MediaFlyoutPageViewModel : SettingsPageViewModel
{
    public MediaFlyoutPageModel PageModel { get; }

    public MediaFlyoutPageViewModel(SettingsWindowViewModel shell, MediaFlyoutPageModel pageModel) : base(shell)
    {
        PageModel = pageModel;
    }

    public string DurationText
    {
        get => Settings.Duration.ToString();
        set
        {
            Settings.Duration = PageModel.ValidateAndClampDuration(value, Settings.Duration);
            OnPropertyChanged();
        }
    }
}
