using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

public partial class NextUpWindowViewModel : ObservableObject
{
    #region View Model Dependencies & Visual Foregrounds

    private readonly ISettingsService _settingsService;

    public NextUpWindowViewModel(
        ISettingsService settingsService,
        NextUpWindowModel model)
    {
        _settingsService = settingsService;
        Model = model;
        Layout = Model.CalculateLayout(0, 0, 0);
        WindowWidth = Layout.WindowWidth;
    }

    public UserSettings Settings => _settingsService.Current;
    public NextUpWindowModel Model { get; }

    [ObservableProperty]
    private double windowWidth = 280;

    [ObservableProperty]
    private NextUpWindowLayout layout = new(280, 50, 960, 176);

    [ObservableProperty]
    private string title = string.Empty;

    [ObservableProperty]
    private string artist = string.Empty;

    [ObservableProperty]
    private string headerText = string.Empty;

    [ObservableProperty]
    private NextUpDisplayMode displayMode;

    [ObservableProperty]
    private BitmapImage? thumbnail;

    [ObservableProperty]
    private Visibility placeholderVisibility = Visibility.Visible;

    [ObservableProperty]
    private Brush iconForeground = ThemeResourceHelper.GetSecondaryTextSolidBrush();

    [ObservableProperty]
    private Brush headerForeground = ThemeResourceHelper.GetSecondaryTextSolidBrush();

    [ObservableProperty]
    private Brush placeholderForeground = ThemeResourceHelper.GetSecondaryTextSolidBrush();

    #endregion

    #region Notification Presentation Configuration & Thumbnail Sync

    public void Configure(NextUpPresentation presentation)
    {
        Title = presentation.Title;
        Artist = presentation.Artist;
        HeaderText = presentation.HeaderText;
        DisplayMode = presentation.DisplayMode;
        Thumbnail = presentation.Thumbnail;
        PlaceholderVisibility = Thumbnail == null ? Visibility.Visible : Visibility.Collapsed;
        CalculateWindowWidth(HeaderText, Title, Artist);
        ApplyAccentColor(presentation.AccentBrush);
    }

    public void UpdateThumbnail(BitmapImage? thumbnail)
    {
        Thumbnail = thumbnail;
        PlaceholderVisibility = thumbnail == null ? Visibility.Visible : Visibility.Collapsed;
    }

    #endregion

    #region Dynamic Layout Width Calculation & Accent Colors

    private void CalculateWindowWidth(string upNextText, string title, string artist)
    {
        double upNextWidth = StringWidth.GetStringWidth(upNextText, 500, 12);
        double titleWidth = StringWidth.GetStringWidth(title, 500, 14);
        double artistWidth = StringWidth.GetStringWidth(artist, 500, 14);
        Layout = Model.CalculateLayout(upNextWidth, titleWidth, artistWidth);
        WindowWidth = Layout.WindowWidth;
    }

    private void ApplyAccentColor(SolidColorBrush? brush)
    {
        var palette = AccentColorResolver.ResolvePalette(
            Settings,
            brush,
            hasReliableAlbumArt: brush is not null);

        var foreground = palette.IsAccentActive
            ? palette.ReadableAccentBrush
            : palette.NeutralSecondaryBrush;
        IconForeground = foreground;
        HeaderForeground = foreground;
        PlaceholderForeground = foreground;
    }
    #endregion
}
