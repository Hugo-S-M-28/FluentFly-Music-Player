namespace FluentFlyoutWPF.Models;

public sealed record MainWindowModel(
    string WindowTitle = "FluentFlyout",
    double DefaultWidth = 1000,
    double DefaultHeight = 700);

public readonly record struct MainWindowLayoutState(
    bool IsCompact,
    bool CenterTitleArtist,
    double WindowWidth,
    double BodyWidth,
    double WindowHeight,
    double SongInfoMaxWidth,
    int ExtraHeight,
    bool IsSeekbarVisible);
