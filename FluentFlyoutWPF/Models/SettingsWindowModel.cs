namespace FluentFlyoutWPF.Models;

public sealed record SettingsWindowModel(
    string WindowTitle = "Settings",
    double DefaultWidth = 800,
    double DefaultHeight = 600);
