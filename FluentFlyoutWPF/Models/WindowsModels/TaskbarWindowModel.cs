namespace FluentFlyoutWPF.Models.WindowsModels;

public sealed record TaskbarWindowModel(
    bool IsVisible = true,
    int NativeWidgetsPadding = 216);
