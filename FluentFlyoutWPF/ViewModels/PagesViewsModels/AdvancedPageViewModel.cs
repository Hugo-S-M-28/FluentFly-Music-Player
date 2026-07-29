using FluentFlyoutWPF.ViewModels.WindowsViewsModels;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public sealed class AdvancedPageViewModel(SettingsWindowViewModel shell)
    : SettingsPageViewModel(shell);
