using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using FluentFlyout.Classes.Utils;
using FluentFlyoutWPF.ViewModels;

namespace FluentFlyoutWPF.Classes.Utils
{
    public class MainWindowAccentColorApplier
    {
        private readonly MainWindow _mainWindow;
        private readonly Action _notifyAccentChanged;
        private readonly Action _updateNowPlayingForegrounds;
        private readonly UserSettings _settings;

        public MainWindowAccentColorApplier(
            MainWindow mainWindow,
            UserSettings settings,
            Action notifyAccentChanged,
            Action updateNowPlayingForegrounds)
        {
            _mainWindow = mainWindow;
            _settings = settings;
            _notifyAccentChanged = notifyAccentChanged;
            _updateNowPlayingForegrounds = updateNowPlayingForegrounds;
        }

        public void ApplyAccentColor(SolidColorBrush? brush, bool notifyOthers = false)
        {
            var palette = AccentColorResolver.ResolvePalette(
                _settings,
                brush,
                hasReliableAlbumArt: brush is not null);

            Action action = () =>
            {
                var primaryTextBrush = ThemeResourceHelper.GetPrimaryTextSolidBrush();
                var secondaryControlBrush = ThemeResourceHelper.GetControlFillSecondarySolidBrush();
                var tertiaryControlBrush = ThemeResourceHelper.GetControlFillTertiarySolidBrush();
                var strokeBrush = ThemeResourceHelper.GetControlStrokeSolidBrush();
                bool isDarkTheme = palette.IsDarkTheme;

                if (palette.IsAccentActive)
                {
                    // Apply to Play/Pause button background
                    _mainWindow.ControlPlayPause.Background = palette.AccentBrush;
                    _mainWindow.ControlPlayPause.Foreground = palette.OnAccentBrush;
                    _mainWindow.ControlPlayPause.BorderThickness = new Thickness(0);
                    
                    // Apply to control icons for consistent theme
                    _mainWindow.SymbolBack.Foreground = palette.ReadableAccentBrush;
                    _mainWindow.SymbolForward.Foreground = palette.ReadableAccentBrush;
                    _mainWindow.ControlBack.Foreground =
                        _mainWindow.ControlForward.Foreground =
                        _mainWindow.ControlRepeat.Foreground =
                        _mainWindow.ControlShuffle.Foreground = palette.ReadableAccentBrush;

                    // Subtle background for other controls
                    _mainWindow.ControlBack.Background = 
                        _mainWindow.ControlForward.Background = 
                        _mainWindow.ControlRepeat.Background = 
                        _mainWindow.ControlShuffle.Background = palette.TertiaryAccentBrush;
                    _mainWindow.ControlBack.BorderBrush =
                        _mainWindow.ControlForward.BorderBrush =
                        _mainWindow.ControlRepeat.BorderBrush =
                        _mainWindow.ControlShuffle.BorderBrush = palette.ReadableAccentBrush;
                    
                    // Apply to Seekbar
                    _mainWindow.Seekbar.Foreground = palette.AccentBrush;

                    // Apply to Glow effect
                    if (_mainWindow.SongImageGlow != null)
                    {
                        _mainWindow.SongImageGlow.Color = palette.AccentBrush.Color;
                        _mainWindow.SongImageGlow.Opacity = 0.6;
                        _mainWindow.SongImageGlow.BlurRadius = 25;
                        _mainWindow.SongImageGlow.ShadowDepth = 0;
                    }
                    
                    // Apply to placeholder
                    _mainWindow.SongImagePlaceholder.Foreground = palette.ReadableAccentBrush;

                    _updateNowPlayingForegrounds();
                }
                else
                {
                    // Reset to theme-aware neutral brushes with stronger contrast.
                    var neutralPrimaryButtonBrush = isDarkTheme
                        ? tertiaryControlBrush
                        : ThemeResourceHelper.GetPrimaryTextSolidBrush();
                    var neutralPrimaryButtonForeground = isDarkTheme
                        ? primaryTextBrush
                        : ThemeResourceHelper.GetContrastBrush(neutralPrimaryButtonBrush.Color);

                    _mainWindow.ControlPlayPause.Background = neutralPrimaryButtonBrush;
                    _mainWindow.ControlPlayPause.Foreground = neutralPrimaryButtonForeground;
                    _mainWindow.ControlPlayPause.BorderBrush = strokeBrush;
                    _mainWindow.ControlPlayPause.BorderThickness = isDarkTheme ? new Thickness(1) : new Thickness(0);

                    _mainWindow.ControlBack.Background =
                        _mainWindow.ControlForward.Background =
                        _mainWindow.ControlRepeat.Background =
                        _mainWindow.ControlShuffle.Background = secondaryControlBrush;
                    _mainWindow.ControlBack.BorderBrush =
                        _mainWindow.ControlForward.BorderBrush =
                        _mainWindow.ControlRepeat.BorderBrush =
                        _mainWindow.ControlShuffle.BorderBrush = strokeBrush;
                    
                    _mainWindow.SymbolBack.Foreground = primaryTextBrush;
                    _mainWindow.SymbolForward.Foreground = primaryTextBrush;
                    _mainWindow.ControlBack.Foreground =
                        _mainWindow.ControlForward.Foreground =
                        _mainWindow.ControlRepeat.Foreground =
                        _mainWindow.ControlShuffle.Foreground = primaryTextBrush;
                    
                    _mainWindow.Seekbar.Foreground = ThemeResourceHelper.GetSecondaryTextSolidBrush();
                    
                    if (_mainWindow.SongImageGlow != null)
                    {
                        _mainWindow.SongImageGlow.Opacity = 0;
                        _mainWindow.SongImageGlow.ShadowDepth = 0;
                    }

                    _mainWindow.SongImagePlaceholder.Foreground = primaryTextBrush;
                }

                if (notifyOthers)
                {
                    _notifyAccentChanged();
                }
            };

            if (_mainWindow.Dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                _ = _mainWindow.Dispatcher.InvokeAsync(action);
            }
        }
    }
}
