using CommunityToolkit.Mvvm.ComponentModel;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

#region Monitored Folder Item ViewModel

public partial class MonitoredFolderItemViewModel : ObservableObject
{
    [ObservableProperty]
    private string path = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibilitySymbol))]
    [NotifyPropertyChangedFor(nameof(ItemOpacity))]
    private bool isHidden;

    public SymbolRegular VisibilitySymbol => IsHidden ? SymbolRegular.EyeOff24 : SymbolRegular.Eye24;

    public double ItemOpacity => IsHidden ? 0.55 : 1.0;

    public MonitoredFolderItemViewModel(string path, bool isHidden)
    {
        this.path = path;
        this.isHidden = isHidden;
    }
}

#endregion
