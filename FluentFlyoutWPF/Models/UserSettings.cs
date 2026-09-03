using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Views.Controls;
using FluentFlyoutWPF.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Xml.Serialization;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using FluentFlyoutWPF.Models.PagesModels;
using PlaybackMode = FluentFlyoutWPF.Models.PlaybackSourceMode;

namespace FluentFlyoutWPF.Models;

public enum AudioOutputDriverKind
{
    StandardWaveOut = 0,
    WasapiShared = 1,
    WasapiExclusive = 2
}

/// <summary>
/// User Settings data model.
/// </summary>
public partial class UserSettings : ObservableObject
{
    #region Setting Property Fields & Clamping Policies

    private static readonly SystemPageModel SystemPresentationPolicy = new();
    private static readonly TaskbarWidgetPageModel TaskbarWidgetPresentationPolicy = new();
    private static readonly TaskbarVisualizerPageModel TaskbarVisualizerPresentationPolicy = new();

    [XmlIgnore]
    private bool _initializing = true;

    [XmlIgnore]
    internal bool SuppressAutoSave { get; set; }

    [XmlIgnore]
    private PlaybackMode _playbackSourceMode = PlaybackMode.InternalPlayer;

    [XmlIgnore]
    private bool _playbackSourceModeLoadedFromXml;

    [XmlIgnore]
    private bool? _legacyInternalPlayerEnabled;

    [XmlIgnore]
    private bool? _legacySystemMediaControlEnabled;

    #endregion

    #region Default Values & Constructor Initialization

    public UserSettings()
    {
        foreach (var supportedLanguage in LocalizationManager.SupportedLanguages)
        {
            LanguageOptions.Add(new LanguageOption(supportedLanguage.Key, supportedLanguage.Value));
        }

        _playbackSourceMode = PlaybackMode.InternalPlayer;
        CompactLayout = false;
        FlyoutSelectedMonitor = 0;
        Position = 0;
        FlyoutAnimationSpeed = 2;
        TargetFpsIndex = 1;
        PlayerInfoEnabled = true;
        RepeatEnabled = true;
        ShuffleEnabled = true;
        Startup = true;
        Duration = 3000;
        NextUpEnabled = true;
        NextUpDuration = 2000;
        NIconLeftClick = 0;
        CenterTitleArtist = true;
        FlyoutAnimationEasingStyle = 2;
        LockKeysEnabled = true;
        LockKeysDuration = 2000;
        AppTheme = 2;
        MediaFlyoutEnabled = true;
        EqualizerEnabled = true;
        ActiveEqPresetName = "Normal";
        EqualizerGains = new float[10];
        EqualizerPreampMode = 1;
        EqualizerManualPreampDb = 0.0f;
        PlaybackSpeed = 1.0f;
        PlaybackPitchSemitones = 0.0f;
        GaplessPlaybackEnabled = true;
        AudioOutputDriverIndex = 0;
        MediaFlyoutAlwaysDisplay = false;
        MediaFlyoutVolumeKeysExcluded = false;
        NIconSymbol = true;
        NIconHide = false;
        DisableIfFullscreen = true;
        LockKeysBoldUi = true;
        LockKeysMonitorPreference = 0;
        LastKnownVersion = "";
        SeekbarEnabled = true;
        PauseOtherSessionsEnabled = false;
        LockKeysAnimated = true;
        LockKeysInsertEnabled = true;
        MediaFlyoutBackgroundBlur = 3;
        MediaFlyoutAcrylicWindowEnabled = true;
        AppLanguage = "es";
        FlowDirection = LayoutFlowDirection.LeftToRight;
        FontFamily = "Segoe UI Variable, Microsoft YaHei UI, Yu Gothic UI";
        NextUpAcrylicWindowEnabled = true;
        LockKeysAcrylicWindowEnabled = true;
        TaskbarWidgetEnabled = true;
        TaskbarWidgetSelectedMonitor = 0;
        TaskbarWidgetAutoHide = false;
        TaskbarWidgetPosition = 1;
        TaskbarWidgetPadding = true;
        TaskbarWidgetManualPadding = 0;
        TaskbarWidgetBackgroundBlur = true;
        TaskbarWidgetHideCompletely = false;
        TaskbarWidgetControlsEnabled = true;
        TaskbarWidgetControlsPosition = 1;
        TaskbarWidgetAnimated = true;
        TaskbarWidgetCornerRadius = 6.0;
        TaskbarVisualizerEnabled = true;
        TaskbarVisualizerPosition = 1;
        TaskbarVisualizerClickable = true;
        TaskbarVisualizerBarCount = 12;
        TaskbarVisualizerCenteredBars = true;
        TaskbarVisualizerBaseline = true;
        TaskbarVisualizerAudioSensitivity = 6;
        TaskbarVisualizerAudioPeakLevel = 5;
        TaskbarVisualizerStereoMode = 1;
        AcrylicBlurOpacity = 175;
        UseAlbumArtAsAccentColor = true;
        UseCustomAccentColor = true;
        CustomAccentColorHex = "#00B7C3";
        LastUpdateNotificationUnixSeconds = 0;
        ShowUpdateNotifications = true;
        ResetLibraryAppearance();
        LibrarySortProperty = "Artist";
        LibrarySortAscending = true;
        LibrarySearchText = string.Empty;
        LibrarySelectedTab = 0;
        LibraryLyricsFilterEnabled = false;
        LibraryPlaylistVisible = true;
        SettingsPaneOpen = true;
        TurntableModeEnabled = true;
        DeveloperModeEnabled = false;
        VerboseLoggingEnabled = false;
    }

    #endregion

    #region Playback Source & Mode

    [XmlIgnore]
    public PlaybackMode PlaybackSourceMode
    {
        get => _playbackSourceMode;
        set
        {
            if (!SetProperty(ref _playbackSourceMode, value))
            {
                return;
            }

            OnPropertyChanged(nameof(InternalPlayerEnabled));
            OnPropertyChanged(nameof(SystemMediaControlEnabled));
            OnPropertyChanged(nameof(IsInternalPlayerMode));
            OnPropertyChanged(nameof(IsExternalMediaControlMode));
        }
    }

    /// <summary>
    /// Enable internal music player (playing local files instead of system media)
    /// </summary>
    [XmlIgnore]
    public bool InternalPlayerEnabled
    {
        get => PlaybackSourceMode == PlaybackMode.InternalPlayer;
        set
        {
            if (value)
            {
                PlaybackSourceMode = PlaybackMode.InternalPlayer;
            }
            else if (PlaybackSourceMode == PlaybackMode.InternalPlayer)
            {
                PlaybackSourceMode = PlaybackMode.ExternalMediaControl;
            }
        }
    }

    /// <summary>
    /// Enable controlling other media applications (Spotify, YouTube, etc.)
    /// </summary>
    [XmlIgnore]
    public bool SystemMediaControlEnabled
    {
        get => PlaybackSourceMode == PlaybackMode.ExternalMediaControl;
        set
        {
            if (value)
            {
                PlaybackSourceMode = PlaybackMode.ExternalMediaControl;
            }
            else if (PlaybackSourceMode == PlaybackMode.ExternalMediaControl)
            {
                PlaybackSourceMode = PlaybackMode.InternalPlayer;
            }
        }
    }

    [XmlIgnore]
    public bool IsInternalPlayerMode => PlaybackSourceMode == PlaybackMode.InternalPlayer;

    [XmlIgnore]
    public bool IsExternalMediaControlMode => PlaybackSourceMode == PlaybackMode.ExternalMediaControl;

    /// <summary>
    /// Pause other media sessions when focusing a new one
    /// </summary>
    [ObservableProperty]
    public partial bool PauseOtherSessionsEnabled { get; set; }

    #endregion

    #region Audio Playback & Volume

    /// <summary>
    /// Player volume (0.0 to 1.0)
    /// </summary>
    [ObservableProperty]
    public partial float Volume { get; set; } = 1.0f;

    /// <summary>
    /// Last playback position in seconds
    /// </summary>
    public double LastPlaybackPosition { get; set; } = 0;

    #endregion

    #region Media Flyout Layout & Display

    /// <summary>
    /// Enable media flyout
    /// </summary>
    [ObservableProperty]
    public partial bool MediaFlyoutEnabled { get; set; }

    /// <summary>
    /// Use a compact layout
    /// </summary>
    [ObservableProperty]
    public partial bool CompactLayout { get; set; }

    /// <summary>
    /// Flyout Target Display
    /// </summary>
    [ObservableProperty]
    public partial int FlyoutSelectedMonitor { get; set; }

    /// <summary>
    /// Flyout position on screen
    /// </summary>
    [ObservableProperty]
    public partial int Position { get; set; }

    /// <summary>
    /// Scale for flyout animation speed
    /// </summary>
    [ObservableProperty]
    public partial int FlyoutAnimationSpeed { get; set; }

    /// <summary>
    /// Animation easing style index
    /// </summary>
    [ObservableProperty]
    public partial int FlyoutAnimationEasingStyle { get; set; }

    /// <summary>
    /// Target frame rate index for animations and visualizers.
    /// 0 = 30 FPS, 1 = 60 FPS (Default), 2 = 120 FPS, 3 = 180 FPS, 4 = 240 FPS, 5 = Sin límite (0)
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveTargetFps))]
    public partial int TargetFpsIndex { get; set; }

    [XmlIgnore]
    public int EffectiveTargetFps => TargetFpsIndex switch
    {
        0 => 30,
        1 => 60,
        2 => 120,
        3 => 180,
        4 => 240,
        5 => 0,
        _ => 60
    };

    /// <summary>
    /// MediaFlyout Always Display
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDurationEditable))]
    public partial bool MediaFlyoutAlwaysDisplay { get; set; }

    [XmlIgnore]
    public bool IsDurationEditable => !MediaFlyoutAlwaysDisplay;

    /// <summary>
    /// Flyout display duration (milliseconds)
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DurationText))]
    public partial int Duration { get; set; }

    [XmlIgnore]
    public string DurationText
    {
        get => Duration.ToString();
        set
        {
            if (int.TryParse(value, out var result))
            {
                Duration = result switch
                {
                    > 10000 => 10000,
                    < 0 => 0,
                    _ => result
                };
            }
            else
            {
                Duration = 3000;
            }

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Exclude volume keys from triggering media flyout
    /// </summary>
    [ObservableProperty]
    public partial bool MediaFlyoutVolumeKeysExcluded { get; set; }

    /// <summary>
    /// Disable flyout when a DirectX exclusive fullscreen app is detected
    /// </summary>
    [ObservableProperty]
    public partial bool DisableIfFullscreen { get; set; }

    #endregion

    #region Media Flyout Controls & Visibility

    /// <summary>
    /// Show player information in the flyout
    /// </summary>
    [ObservableProperty]
    public partial bool PlayerInfoEnabled { get; set; }

    /// <summary>
    /// Enable repeat button
    /// </summary>
    [ObservableProperty]
    public partial bool RepeatEnabled { get; set; }

    /// <summary>
    /// Enable shuffle button
    /// </summary>
    [ObservableProperty]
    public partial bool ShuffleEnabled { get; set; }

    /// <summary>
    /// Center the title and artist text
    /// </summary>
    [ObservableProperty]
    public partial bool CenterTitleArtist { get; set; }

    /// <summary>
    /// Show seekbar if the player supports it
    /// </summary>
    [ObservableProperty]
    public partial bool SeekbarEnabled { get; set; }

    /// <summary>
    /// Enable turntable mode in the home page
    /// </summary>
    [ObservableProperty]
    public partial bool TurntableModeEnabled { get; set; }

    #endregion

    #region Media Backdrop & Visual Style

    /// <summary>
    /// Preset for media flyout background blur styles
    /// </summary>
    [ObservableProperty]
    public partial int MediaFlyoutBackgroundBlur { get; set; }

    /// <summary>
    /// Enable acrylic blur effect on the flyout window
    /// </summary>
    [ObservableProperty]
    public partial bool MediaFlyoutAcrylicWindowEnabled { get; set; }

    /// <summary>
    /// Enable acrylic blur effect on the Next Up window
    /// </summary>
    [ObservableProperty]
    public partial bool NextUpAcrylicWindowEnabled { get; set; }

    /// <summary>
    /// Enable acrylic blur effect on the Lock Keys window
    /// </summary>
    [ObservableProperty]
    public partial bool LockKeysAcrylicWindowEnabled { get; set; }

    /// <summary>
    /// Gets or sets the opacity level of the acrylic blur effect.
    /// </summary>
    [ObservableProperty]
    public partial uint AcrylicBlurOpacity { get; set; }

    partial void OnAcrylicBlurOpacityChanged(uint oldValue, uint newValue)
    {
        if (_initializing) return;
        uint clamped = SystemPresentationPolicy.ClampAcrylicBlurOpacity(newValue);
        if (clamped != newValue)
        {
            AcrylicBlurOpacity = clamped;
        }
    }

    #endregion

    #region Theme & Accent Colors

    /// <summary>
    /// App theme. 0 for default, 1 for light, 2 for dark.
    /// </summary>
    [ObservableProperty]
    public partial int AppTheme { get; set; }

    [ObservableProperty]
    public partial bool UseAlbumArtAsAccentColor { get; set; }

    [ObservableProperty]
    public partial bool UseCustomAccentColor { get; set; }

    [ObservableProperty]
    public partial string CustomAccentColorHex { get; set; } = "#808080";

    [XmlIgnore]
    public bool IsCustomAccentColorHexValid
        => IsValidColorHex(CustomAccentColorHex);

    [XmlIgnore]
    public bool HasCustomAccentColorHexError
        => UseCustomAccentColor && !IsCustomAccentColorHexValid;

    [XmlIgnore]
    public string CustomAccentColorHexValidationMessage
        => HasCustomAccentColorHexError ? "Use #RRGGBB or #AARRGGBB." : string.Empty;

    private static bool IsValidColorHex(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value[0] != '#')
        {
            return false;
        }

        ReadOnlySpan<char> digits = value.AsSpan(1);
        return (digits.Length == 6 || digits.Length == 8) &&
               uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _);
    }

    partial void OnUseCustomAccentColorChanged(bool oldValue, bool newValue)
    {
        if (oldValue == newValue || _initializing) return;
        OnPropertyChanged(nameof(HasCustomAccentColorHexError));
        OnPropertyChanged(nameof(CustomAccentColorHexValidationMessage));
    }

    partial void OnCustomAccentColorHexChanged(string oldValue, string newValue)
    {
        if (oldValue == newValue || _initializing) return;
        OnPropertyChanged(nameof(IsCustomAccentColorHexValid));
        OnPropertyChanged(nameof(HasCustomAccentColorHexError));
        OnPropertyChanged(nameof(CustomAccentColorHexValidationMessage));
    }

    /// <summary>
    /// Enables or disables the accent color glowing outline around cover art across the app.
    /// </summary>
    [ObservableProperty]
    public partial bool CoverArtGlowEnabled { get; set; } = true;

    #endregion

    #region Taskbar Widget & Visualizer

    /// <summary>
    /// Gets or sets a value indicating whether the taskbar widget is enabled
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarWidgetEnabled { get; set; }

    /// <summary>
    /// Widget Target Display
    /// </summary>
    [ObservableProperty]
    public partial int TaskbarWidgetSelectedMonitor { get; set; }

    /// <summary>
    /// Autohide Widget after a few milliseconds after pause 
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarWidgetAutoHide { get; set; }

    /// <summary>
    /// Gets or sets the position of the taskbar widget, represented as an integer value.
    /// 0: Left, 1: Center, 2: Right
    /// </summary>
    [ObservableProperty]
    public partial int TaskbarWidgetPosition { get; set; }

    /// <summary>
    /// Determines whether padding should be applied to the taskbar widget for the native Windows Widgets button
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarWidgetPadding { get; set; }

    /// <summary>
    /// Manual padding value in pixels applied to the taskbar widget
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TaskbarWidgetManualPaddingText))]
    public partial int TaskbarWidgetManualPadding { get; set; }

    [XmlIgnore]
    public string TaskbarWidgetManualPaddingText
    {
        get => TaskbarWidgetManualPadding.ToString();
        set
        {
            if (int.TryParse(value, out var result))
            {
                TaskbarWidgetManualPadding = result switch
                {
                    > 9999 => 9999,
                    < -9999 => -9999,
                    _ => result
                };
            }
            else
            {
                TaskbarWidgetManualPadding = 0;
            }

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets a value indication whether the taskbar widget background should have a blur effect
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarWidgetBackgroundBlur { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the taskbar widget should be completely hidden from view when no media is playing.
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarWidgetHideCompletely { get; set; }

    /// <summary>
    /// Whether taskbar widget controls (pause, previous, next) are enabled.
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarWidgetControlsEnabled { get; set; }

    /// <summary>
    /// Position of the taskbar widget controls. 0: Left, 1: Right
    /// </summary>
    [ObservableProperty]
    public partial int TaskbarWidgetControlsPosition { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the taskbar widget should play animations.
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarWidgetAnimated { get; set; }

    /// <summary>
    /// Corner radius for the taskbar widget (0 = square, 6 = default, 20 = pill shape).
    /// </summary>
    [ObservableProperty]
    public partial double TaskbarWidgetCornerRadius { get; set; }

    partial void OnTaskbarWidgetCornerRadiusChanged(double oldValue, double newValue)
    {
        if (_initializing) return;
        double clamped = TaskbarWidgetPresentationPolicy.ClampCornerRadius(newValue);
        if (!clamped.Equals(newValue)) TaskbarWidgetCornerRadius = clamped;
    }

    /// <summary>
    /// Gets or sets a value indicating whether the taskbar visualizer is enabled.
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarVisualizerEnabled { get; set; }

    /// <summary>
    /// Position of the visualizer, where 0 and 1 are to the left or right of the widget.
    /// </summary>
    [ObservableProperty]
    public partial int TaskbarVisualizerPosition { get; set; }

    /// <summary>
    /// Whether the visualizer is clickable to open the visualizer settings page.
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarVisualizerClickable { get; set; }

    /// <summary>
    /// Indicates whether the visualizer has content to display, and is not persisted since it's only relevant at runtime.
    /// </summary>
    [XmlIgnore]
    [ObservableProperty]
    public partial bool TaskbarVisualizerHasContent { get; set; }

    /// <summary>
    /// The number of visualizer bars to display.
    /// </summary>
    [ObservableProperty]
    public partial int TaskbarVisualizerBarCount { get; set; }

    partial void OnTaskbarVisualizerBarCountChanged(int oldValue, int newValue)
    {
        if (_initializing) return;
        int clamped = TaskbarVisualizerPresentationPolicy.ClampBarCount(newValue);
        if (clamped != newValue) TaskbarVisualizerBarCount = clamped;
    }

    /// <summary>
    /// Whether the visualizer should be symmetrical/mirrored.
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarVisualizerCenteredBars { get; set; }

    /// <summary>
    /// Gets or sets whether a bar baseline is shown.
    /// </summary>
    [ObservableProperty]
    public partial bool TaskbarVisualizerBaseline { get; set; }

    partial void OnTaskbarVisualizerBaselineChanged(bool oldValue, bool newValue)
    {
        if (oldValue == newValue || _initializing || newValue == false) return;
        TaskbarVisualizerHasContent = true;
    }

    /// <summary>
    /// Stereo processing mode for the visualizer. 0 = Mono (averaged L+R), 1 = Stereo Mirror (L|R).
    /// </summary>
    [ObservableProperty]
    public partial int TaskbarVisualizerStereoMode { get; set; }

    /// <summary>
    /// Gets or sets the audio sensitivity for the taskbar visualizer from 1 to 3, where 2 is the default.
    /// </summary>
    [ObservableProperty]
    public partial int TaskbarVisualizerAudioSensitivity { get; set; }

    partial void OnTaskbarVisualizerAudioSensitivityChanged(int oldValue, int newValue)
    {
        if (oldValue == newValue || _initializing) return;

        int clamped = TaskbarVisualizerPresentationPolicy.ClampAudioSensitivity(newValue);
        if (clamped != newValue)
        {
            TaskbarVisualizerAudioSensitivity = clamped;
            return;
        }

        float minDb = -20f - (newValue * 8f);
        float maxDb = -45f + (TaskbarVisualizerAudioPeakLevel * 5f);

        if (minDb >= maxDb - 10f)
        {
            int requiredPeak = (int)Math.Ceiling((minDb + 10f + 45f) / 5f);
            TaskbarVisualizerAudioPeakLevel = Math.Clamp(requiredPeak, 1, 10);
        }
    }

    /// <summary>
    /// The audio peak level for the taskbar visualizer from 1 to 3.
    /// This is used to calibrate the visualizer bar height to the audio output.
    /// </summary>
    [ObservableProperty]
    public partial int TaskbarVisualizerAudioPeakLevel { get; set; }

    partial void OnTaskbarVisualizerAudioPeakLevelChanged(int oldValue, int newValue)
    {
        if (oldValue == newValue || _initializing) return;

        int clamped = TaskbarVisualizerPresentationPolicy.ClampAudioPeakLevel(newValue);
        if (clamped != newValue)
        {
            TaskbarVisualizerAudioPeakLevel = clamped;
            return;
        }

        float maxDb = -45f + (newValue * 5f);
        float minDb = -20f - (TaskbarVisualizerAudioSensitivity * 8f);

        if (maxDb <= minDb + 10f)
        {
            int requiredSens = (int)Math.Floor((-20f - (maxDb - 10f)) / 8f);
            TaskbarVisualizerAudioSensitivity = Math.Clamp(requiredSens, 1, 10);
        }
    }

    /// <summary>
    /// Current audio peak level for UI visualization (0-100). Not persisted.
    /// </summary>
    [XmlIgnore]
    [ObservableProperty]
    public partial double TaskbarVisualizerCurrentLevel { get; set; }

    /// <summary>
    /// Current calibrated level mapped within the user's sensitivity and peak limits (0-100). Not persisted.
    /// </summary>
    [XmlIgnore]
    [ObservableProperty]
    public partial double TaskbarVisualizerCalibratedLevel { get; set; }

    /// <summary>
    /// Always true — the app is free software, all features are unlocked.
    /// </summary>
    [XmlIgnore]
    public bool IsPremiumUnlocked => true;

    #endregion

    #region Lock Keys Integration

    /// <summary>
    /// Enable lock keys flyout (shows Caps/Num/Scroll status)
    /// </summary>
    [ObservableProperty]
    public partial bool LockKeysEnabled { get; set; }

    /// <summary>
    /// Lock keys flyout display duration (milliseconds)
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LockKeysDurationText))]
    public partial int LockKeysDuration { get; set; }

    [XmlIgnore]
    public string LockKeysDurationText
    {
        get => LockKeysDuration.ToString();
        set
        {
            if (int.TryParse(value, out var result))
            {
                LockKeysDuration = result switch
                {
                    > 10000 => 10000,
                    < 250 => 250,
                    _ => result
                };
            }
            else
            {
                LockKeysDuration = 2000;
            }

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Use bold symbol and font in the lock keys flyout
    /// </summary>
    [ObservableProperty]
    [XmlElement(ElementName = "LockKeysBoldUI")]
    public partial bool LockKeysBoldUi { get; set; }

    /// <summary>
    /// Selects which monitor to use for the lock keys flyout when multiple monitors are in use.
    /// 0 = Default behavior, 1 = Monitor containing the focused window, 2 = Monitor containing the cursor.
    /// </summary>
    [ObservableProperty]
    public partial int LockKeysMonitorPreference { get; set; }

    /// <summary>
    /// Enable subtle animations for the lock keys flyout indicator
    /// </summary>
    [ObservableProperty]
    public partial bool LockKeysAnimated { get; set; }

    /// <summary>
    /// Show LockKeys flyout when the Insert key is pressed
    /// </summary>
    [ObservableProperty]
    public partial bool LockKeysInsertEnabled { get; set; }

    #endregion

    #region Next Up Notifications

    /// <summary>
    /// Enable the 'Next Up' flyout (experimental)
    /// </summary>
    [ObservableProperty]
    public partial bool NextUpEnabled { get; set; }

    /// <summary>
    /// 'Next Up' flyout display duration (milliseconds)
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NextUpDurationText))]
    public partial int NextUpDuration { get; set; }

    [XmlIgnore]
    public string NextUpDurationText
    {
        get => NextUpDuration.ToString();
        set
        {
            if (int.TryParse(value, out var result))
            {
                NextUpDuration = result switch
                {
                    > 10000 => 10000,
                    < 0 => 0,
                    _ => result
                };
            }
            else
            {
                NextUpDuration = 2000;
            }

            OnPropertyChanged();
        }
    }

    #endregion

    #region Library Management & Appearance

    /// <summary>
    /// User selected music library folders
    /// </summary>
    public ObservableCollection<string> MusicLibraryFolders { get; set; } = new ObservableCollection<string>();

    /// <summary>
    /// File or folder paths excluded from the music library
    /// </summary>
    public ObservableCollection<string> ExcludedLibraryPaths { get; set; } = new ObservableCollection<string>();

    /// <summary>
    /// User selected music library folders that are hidden/disabled from the library
    /// </summary>
    public ObservableCollection<string> HiddenMusicLibraryFolders { get; set; } = new ObservableCollection<string>();

    /// <summary>
    /// Size of track icons in the library list view
    /// </summary>
    [ObservableProperty]
    public partial double LibraryTrackIconSize { get; set; } = LibraryAppearanceRules.DefaultTrackIconSize;

    partial void OnLibraryTrackIconSizeChanged(double oldValue, double newValue)
    {
        if (_initializing) return;
        double clamped = LibraryAppearanceRules.NormalizeTrackIconSize(newValue);
        if (!clamped.Equals(newValue)) LibraryTrackIconSize = clamped;
        OnPropertyChanged(nameof(LibraryQueueItemCornerRadius));
        OnPropertyChanged(nameof(LibraryGridItemCornerRadius));
    }

    /// <summary>
    /// Size of album/artist items in the library grid view
    /// </summary>
    [ObservableProperty]
    public partial double LibraryGridItemSize { get; set; } = LibraryAppearanceRules.DefaultGridItemSize;

    partial void OnLibraryGridItemSizeChanged(double oldValue, double newValue)
    {
        if (_initializing) return;
        double clamped = LibraryAppearanceRules.NormalizeGridItemSize(newValue);
        if (!clamped.Equals(newValue)) LibraryGridItemSize = clamped;
        OnPropertyChanged(nameof(LibraryGridItemCornerRadius));
    }

    /// <summary>
    /// Corner radius for library items
    /// </summary>
    [ObservableProperty]
    public partial double LibraryItemCornerRadius { get; set; } = LibraryAppearanceRules.DefaultCornerRadius;

    partial void OnLibraryItemCornerRadiusChanged(double oldValue, double newValue)
    {
        if (_initializing) return;
        double clamped = LibraryAppearanceRules.NormalizeCornerRadius(newValue);
        if (!clamped.Equals(newValue)) LibraryItemCornerRadius = clamped;
        OnPropertyChanged(nameof(LibraryQueueItemCornerRadius));
        OnPropertyChanged(nameof(LibraryGridItemCornerRadius));
    }

    public double LibraryQueueItemCornerRadius =>
        LibraryAppearanceRules.ScaleCornerRadius(
            LibraryItemCornerRadius,
            LibraryTrackIconSize,
            LibraryAppearanceRules.DefaultTrackIconSize);

    public double LibraryGridItemCornerRadius =>
        LibraryAppearanceRules.ScaleCornerRadius(
            LibraryItemCornerRadius,
            LibraryTrackIconSize,
            LibraryGridItemSize);

    /// <summary>
    /// Preferred library sort property
    /// </summary>
    [ObservableProperty]
    public partial string LibrarySortProperty { get; set; } = "Title";

    /// <summary>
    /// Preferred library sort direction
    /// </summary>
    [ObservableProperty]
    public partial bool LibrarySortAscending { get; set; } = true;

    /// <summary>
    /// Last search text in library
    /// </summary>
    [ObservableProperty]
    public partial string LibrarySearchText { get; set; } = string.Empty;

    /// <summary>
    /// Last selected tab in library (0: Songs, 1: Albums, 2: Artists)
    /// </summary>
    [ObservableProperty]
    public partial int LibrarySelectedTab { get; set; } = 0;

    /// <summary>
    /// Whether the lyrics filter is active in the library
    /// </summary>
    [ObservableProperty]
    public partial bool LibraryLyricsFilterEnabled { get; set; } = false;

    /// <summary>
    /// Whether the playlist sidebar is visible in the library
    /// </summary>
    [ObservableProperty]
    public partial bool LibraryPlaylistVisible { get; set; } = false;

    /// <summary>
    /// Whether the navigation sidebar pane in the settings window is open (expanded) or closed (compact).
    /// </summary>
    [ObservableProperty]
    public partial bool SettingsPaneOpen { get; set; } = true;

    public void ResetLibraryAppearance()
    {
        ApplyLibraryAppearance(LibraryAppearanceRules.DefaultProfile);
    }

    public void ApplyLibraryAppearance(LibraryAppearanceProfile profile)
    {
        LibraryAppearanceProfile normalized = LibraryAppearanceRules.Normalize(profile);
        LibraryGridItemSize = normalized.GridItemSize;
        LibraryTrackIconSize = normalized.TrackIconSize;
        LibraryItemCornerRadius = normalized.CornerRadius;
    }

    #endregion

    #region Audio Effects (Equalizer, Speed, Pitch, Gapless)

    /// <summary>
    /// Whether the equalizer is enabled
    /// </summary>
    [ObservableProperty]
    public partial bool EqualizerEnabled { get; set; } = true;

    /// <summary>
    /// Name of the active EQ preset
    /// </summary>
    [ObservableProperty]
    public partial string ActiveEqPresetName { get; set; } = "Normal";

    /// <summary>
    /// Custom gains for the 10 EQ bands
    /// </summary>
    [ObservableProperty]
    public partial float[] EqualizerGains { get; set; } = new float[10];

    /// <summary>
    /// Equalizer preamplifier operating mode (0 = Auto, 1 = Manual).
    /// </summary>
    [ObservableProperty]
    public partial int EqualizerPreampMode { get; set; } = 1;

    /// <summary>
    /// User-defined manual preamplifier gain in dB (-12.0 to +12.0 dB).
    /// </summary>
    [ObservableProperty]
    public partial float EqualizerManualPreampDb { get; set; } = 0.0f;

    /// <summary>
    /// Playback speed multiplier (0.1x to 4.0x; 1.0 = normal)
    /// </summary>
    [ObservableProperty]
    public partial float PlaybackSpeed { get; set; } = 1.0f;

    /// <summary>
    /// Pitch offset in semitones (-12 to +12; 0 = original pitch)
    /// </summary>
    [ObservableProperty]
    public partial float PlaybackPitchSemitones { get; set; } = 0.0f;

    /// <summary>
    /// Enables seamless gapless playback between continuous audio tracks without silence.
    /// </summary>
    [ObservableProperty]
    public partial bool GaplessPlaybackEnabled { get; set; } = true;

    /// <summary>
    /// Selected audio output driver (Standard WaveOut, WASAPI Shared, or WASAPI Exclusive Bit-Perfect).
    /// </summary>
    [ObservableProperty]
    public partial int AudioOutputDriverIndex { get; set; } = 0;

    [XmlIgnore]
    public AudioOutputDriverKind AudioOutputDriver
    {
        get => (AudioOutputDriverKind)Math.Clamp(AudioOutputDriverIndex, 0, 2);
        set => AudioOutputDriverIndex = (int)value;
    }

    #endregion

    #region System, Updates, Language & Diagnostics

    /// <summary>
    /// Start minimized to tray when Windows starts
    /// </summary>
    [ObservableProperty]
    public partial bool Startup { get; set; }

    /// <summary>
    /// Tray icon left-click behavior
    /// </summary>
    [ObservableProperty]
    [XmlElement(ElementName = "nIconLeftClick")]
    public partial int NIconLeftClick { get; set; }

    /// <summary>
    /// Use symbol-style tray icon
    /// </summary>
    [ObservableProperty]
    [XmlElement(ElementName = "nIconSymbol")]
    public partial bool NIconSymbol { get; set; }

    partial void OnNIconSymbolChanged(bool oldValue, bool newValue)
    {
        if (oldValue == newValue || _initializing) return;

        if (newValue && NIconHide)
        {
            NIconHide = false;
        }
    }

    /// <summary>
    /// Hide tray icon completely
    /// </summary>
    [ObservableProperty]
    public partial bool NIconHide { get; set; }

    /// <summary>
    /// Determines if the user has updated to a new version
    /// </summary>
    [ObservableProperty]
    public partial string LastKnownVersion { get; set; }

    /// <summary>
    /// Last time the program has sent an update notification in Unix seconds.
    /// </summary>
    [ObservableProperty]
    public partial long LastUpdateNotificationUnixSeconds { get; set; }

    /// <summary>
    /// Determines whether user will get Windows notifications when a new update is available.
    /// </summary>
    [ObservableProperty]
    public partial bool ShowUpdateNotifications { get; set; }

    /// <summary>
    /// User's preferred app language (e.g., "system" for system default)
    /// </summary>
    [ObservableProperty]
    public partial string AppLanguage { get; set; }

    partial void OnAppLanguageChanged(string oldValue, string newValue)
    {
        if (oldValue == newValue) return;
        SelectedLanguage = LanguageOptions.First(l => l.Tag == newValue);
    }

    /// <summary>
    /// Language Options
    /// </summary>
    [XmlIgnore]
    public ObservableCollection<LanguageOption> LanguageOptions { get; } = [];

    [XmlIgnore]
    [ObservableProperty]
    public partial LanguageOption SelectedLanguage { get; set; }

    partial void OnSelectedLanguageChanged(LanguageOption oldValue, LanguageOption newValue)
    {
        if (oldValue == newValue || _initializing) return;
        AppLanguage = newValue.Tag;
    }

    [XmlIgnore]
    [ObservableProperty]
    public partial LayoutFlowDirection FlowDirection { get; set; }

    [XmlIgnore]
    [ObservableProperty]
    public partial string FontFamily { get; set; }

    /// <summary>
    /// Enable developer mode tools and diagnostics
    /// </summary>
    [ObservableProperty]
    [XmlElement(ElementName = "DeveloperModeEnabled")]
    public partial bool DeveloperModeEnabled { get; set; }

    partial void OnDeveloperModeEnabledChanged(bool value)
    {
        if (value && !DeveloperModePolicy.IsAvailable)
        {
            DeveloperModeEnabled = false;
            return;
        }

        if (!value)
        {
            VerboseLoggingEnabled = false;
        }
    }

    /// <summary>
    /// Enable verbose log file and detailed memory logging
    /// </summary>
    [ObservableProperty]
    [XmlElement(ElementName = "VerboseLoggingEnabled")]
    public partial bool VerboseLoggingEnabled { get; set; }

    partial void OnVerboseLoggingEnabledChanged(bool value)
    {
        if (value &&
            (!DeveloperModePolicy.IsAvailable || !DeveloperModeEnabled))
        {
            VerboseLoggingEnabled = false;
        }
    }

    #endregion

    #region XML Serialization & Legacy Migration

    /// <summary>
    /// Serialized playback mode for new settings files.
    /// </summary>
    [Browsable(false)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [XmlElement(ElementName = "PlaybackSourceMode")]
    public string PlaybackSourceModeSerialized
    {
        get => PlaybackSourceMode.ToString();
        set
        {
            if (Enum.TryParse<PlaybackMode>(value, out var mode))
            {
                _playbackSourceMode = mode;
                _playbackSourceModeLoadedFromXml = true;
            }
        }
    }

    /// <summary>
    /// Legacy migration hook for old settings.xml files.
    /// </summary>
    [Browsable(false)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [XmlElement(ElementName = "InternalPlayerEnabled")]
    public bool LegacyInternalPlayerEnabled
    {
        get => InternalPlayerEnabled;
        set => _legacyInternalPlayerEnabled = value;
    }

    /// <summary>
    /// Legacy migration hook for old settings.xml files.
    /// </summary>
    [Browsable(false)]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [XmlElement(ElementName = "SystemMediaControlEnabled")]
    public bool LegacySystemMediaControlEnabled
    {
        get => SystemMediaControlEnabled;
        set => _legacySystemMediaControlEnabled = value;
    }

    public bool ShouldSerializeLegacyInternalPlayerEnabled() => false;

    public bool ShouldSerializeLegacySystemMediaControlEnabled() => false;

    #endregion

    #region Normalization & Initialization Lifecycle

    /// <summary>
    /// Called after deserialization to finalize initialization
    /// </summary>
    internal void CompleteInitialization(IReadOnlyList<string>? defaultLibraryFolders = null)
    {
        try
        {
            EnsureDefaultLibraryFolders(defaultLibraryFolders);
            RemoveDuplicateLibraryEntries();
            InitializePlaybackSourceMode();
            NormalizeTrayIconSettings();
            NormalizeDeveloperSettings();
            NormalizePresentationSettings();
            SubscribeToCollectionChanges();
        }
        catch
        {
            // Preserve a usable partially migrated settings object. Infrastructure
            // records deserialization failures before invoking this pure state pass.
        }
        finally
        {
            _initializing = false;
        }
    }

    private void NormalizeDeveloperSettings()
    {
        if (!DeveloperModePolicy.IsAvailable)
        {
            DeveloperModeEnabled = false;
            VerboseLoggingEnabled = false;
            return;
        }

        if (!DeveloperModeEnabled)
        {
            VerboseLoggingEnabled = false;
        }
    }

    private void NormalizeTrayIconSettings()
    {
        if (NIconSymbol && NIconHide)
        {
            NIconHide = false;
        }
    }

    private void SubscribeToCollectionChanges()
    {
        MusicLibraryFolders.CollectionChanged -= MusicLibraryFolders_CollectionChanged;
        ExcludedLibraryPaths.CollectionChanged -= ExcludedLibraryPaths_CollectionChanged;
        HiddenMusicLibraryFolders.CollectionChanged -= HiddenMusicLibraryFolders_CollectionChanged;

        MusicLibraryFolders.CollectionChanged += MusicLibraryFolders_CollectionChanged;
        ExcludedLibraryPaths.CollectionChanged += ExcludedLibraryPaths_CollectionChanged;
        HiddenMusicLibraryFolders.CollectionChanged += HiddenMusicLibraryFolders_CollectionChanged;
    }

    private void MusicLibraryFolders_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        PersistCollectionChange(nameof(MusicLibraryFolders));
    }

    private void ExcludedLibraryPaths_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        PersistCollectionChange(nameof(ExcludedLibraryPaths));
    }

    private void HiddenMusicLibraryFolders_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        PersistCollectionChange(nameof(HiddenMusicLibraryFolders));
    }

    private void PersistCollectionChange(string propertyName)
    {
        if (_initializing)
        {
            return;
        }

        OnPropertyChanged(new PropertyChangedEventArgs(propertyName));
    }

    private void InitializePlaybackSourceMode()
    {
        _playbackSourceMode = _playbackSourceModeLoadedFromXml
            ? _playbackSourceMode
            : ResolvePlaybackSourceMode(_legacyInternalPlayerEnabled, _legacySystemMediaControlEnabled);
    }

    private static PlaybackMode ResolvePlaybackSourceMode(bool? legacyInternalPlayerEnabled, bool? legacySystemMediaControlEnabled)
    {
        return (legacyInternalPlayerEnabled, legacySystemMediaControlEnabled) switch
        {
            (true, false) => PlaybackMode.InternalPlayer,
            (false, true) => PlaybackMode.ExternalMediaControl,
            _ => PlaybackMode.InternalPlayer
        };
    }

    private void EnsureDefaultLibraryFolders(IReadOnlyList<string>? defaultLibraryFolders)
    {
        if (MusicLibraryFolders.Count > 0)
        {
            return;
        }

        if (defaultLibraryFolders != null)
        {
            foreach (string folder in defaultLibraryFolders)
            {
                if (!string.IsNullOrWhiteSpace(folder) &&
                    !MusicLibraryFolders.Contains(folder, StringComparer.OrdinalIgnoreCase))
                {
                    MusicLibraryFolders.Add(folder);
                }
            }
        }

        if (MusicLibraryFolders.Count == 0)
        {
            MusicLibraryFolders.Add(EnvironmentPathResolver.UserMusicPath);
        }
    }

    private void NormalizePresentationSettings()
    {
        AcrylicBlurOpacity = SystemPresentationPolicy.ClampAcrylicBlurOpacity(AcrylicBlurOpacity);
        ApplyLibraryAppearance(new LibraryAppearanceProfile(
            LibraryGridItemSize,
            LibraryTrackIconSize,
            LibraryItemCornerRadius));
        TaskbarWidgetCornerRadius = TaskbarWidgetPresentationPolicy.ClampCornerRadius(TaskbarWidgetCornerRadius);
        TaskbarVisualizerBarCount = TaskbarVisualizerPresentationPolicy.ClampBarCount(TaskbarVisualizerBarCount);
        TaskbarVisualizerAudioSensitivity =
            TaskbarVisualizerPresentationPolicy.ClampAudioSensitivity(TaskbarVisualizerAudioSensitivity);
        TaskbarVisualizerAudioPeakLevel =
            TaskbarVisualizerPresentationPolicy.ClampAudioPeakLevel(TaskbarVisualizerAudioPeakLevel);
    }

    private void RemoveDuplicateLibraryEntries()
    {
        RemoveDuplicateEntries(MusicLibraryFolders);
        RemoveDuplicateEntries(ExcludedLibraryPaths);
        RemoveDuplicateEntries(HiddenMusicLibraryFolders);
    }

    private static void RemoveDuplicateEntries(ObservableCollection<string> paths)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < paths.Count; i++)
        {
            string? path = paths[i]?.Trim();

            if (string.IsNullOrWhiteSpace(path) ||
                !seen.Add(EnvironmentPathResolver.GetComparisonKey(path)))
            {
                paths.RemoveAt(i);
                i--;
                continue;
            }

            if (!string.Equals(paths[i], path, StringComparison.Ordinal))
            {
                paths[i] = path;
            }
        }
    }

    #endregion

    #region Property Change Interception & Notification

    /// <summary>
    /// Automatically save settings whenever a property changes.
    /// </summary>
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
    }

    /// <summary>
    /// Public wrapper to trigger OnPropertyChanged from external services
    /// </summary>
    public void NotifyPropertyChanged(string propertyName)
    {
        OnPropertyChanged(new PropertyChangedEventArgs(propertyName));
    }

    #endregion
}
