using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Helpers;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using Wpf.Ui.Controls;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services.Audio;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

public partial class AudioEffectsSettingsWindowViewModel : ObservableObject, IDisposable
{
    #region Audio DSP Dependencies & Initialization Lifecycle

    private readonly AudioEffectsService _audioEffectsService;
    private readonly ISettingsService _settingsService;
    private bool _disposed;
    public UserSettings Settings => _settingsService.Current;

    public ObservableCollection<EqualizerBandViewModel> Bands { get; } = [];
    public ObservableCollection<EqualizerPresetViewModel> Presets { get; } = [];

    [ObservableProperty]
    private bool isEnabled;

    [ObservableProperty]
    private string activePresetName = "Normal";

    // ── Speed ────────────────────────────────────────────────────────────────

    [ObservableProperty]
    private double playbackSpeed = 1.0;

    [ObservableProperty]
    private string speedLabel = "1.00x";

    public ObservableCollection<AudioEffectPresetItemViewModel> SpeedRow1Presets { get; } =
    [
        new(0.25, "0.25x"),
        new(0.75, "0.75x"),
        new(1.50, "1.5x"),
        new(3.00, "3.0x")
    ];

    public ObservableCollection<AudioEffectPresetItemViewModel> SpeedRow2Presets { get; } =
    [
        new(0.50, "0.5x"),
        new(1.00, "Normal (1.0x)", "Speed_Normal", SymbolRegular.ArrowCounterclockwise24),
        new(2.00, "2.0x")
    ];

    // ── Pitch ─────────────────────────────────────────────────────────────────

    [ObservableProperty]
    private double pitchSemitones = 0.0;

    [ObservableProperty]
    private string pitchLabel = "0 st";

    public ObservableCollection<AudioEffectPresetItemViewModel> PitchRow1Presets { get; } =
    [
        new(-12, "−12 st"),
        new(-3, "−3 st"),
        new(3, "+3 st"),
        new(12, "+12 st")
    ];

    public ObservableCollection<AudioEffectPresetItemViewModel> PitchRow2Presets { get; } =
    [
        new(-6, "−6 st"),
        new(0, "Original (0 st)", "Pitch_Original", SymbolRegular.ArrowCounterclockwise24),
        new(6, "+6 st")
    ];

    // ── Preamp & Advanced EQ ───────────────────────────────────────────────

    [ObservableProperty]
    private PreampMode preampMode = PreampMode.Manual;

    [ObservableProperty]
    private double manualPreampDb = 0.0;

    [ObservableProperty]
    private string preampLabel = "Manual (0.0 dB)";

    public AudioEffectsSettingsWindowModel WindowModel { get; }

    public AudioEffectsSettingsWindowViewModel(
        AudioEffectsService audioEffectsService,
        ISettingsService settingsService,
        AudioEffectsSettingsWindowModel windowModel)
    {
        _audioEffectsService = audioEffectsService;
        _settingsService = settingsService;
        WindowModel = windowModel;

        foreach (var band in _audioEffectsService.Bands)
        {
            Bands.Add(new EqualizerBandViewModel(band, WindowModel, OnBandGainChanged));
        }

        foreach (var preset in _audioEffectsService.Presets)
        {
            Presets.Add(new EqualizerPresetViewModel(preset));
        }

        SyncFromService();
        _audioEffectsService.PropertyChanged += AudioEffectsService_PropertyChanged;
    }

    #endregion

    #region Headroom & Preamp Configuration

    partial void OnPreampModeChanged(PreampMode value)
    {
        if (_audioEffectsService.PreampMode != value)
        {
            _audioEffectsService.PreampMode = value;
            UpdatePreampLabel();
        }
    }

    partial void OnManualPreampDbChanged(double value)
    {
        float clamped = (float)Math.Clamp(value, -12.0, 12.0);
        if (Math.Abs(_audioEffectsService.ManualPreampDb - clamped) > 0.01f)
        {
            if (PreampMode != PreampMode.Manual)
            {
                PreampMode = PreampMode.Manual;
            }
            _audioEffectsService.ManualPreampDb = clamped;
            UpdatePreampLabel();
        }
    }

    private void UpdatePreampLabel()
    {
        PreampLabel = _audioEffectsService.PreampMode == PreampMode.Auto
            ? $"Auto ({_audioEffectsService.ComputedAutoPreampDb:+0.0;-0.0;0.0} dB)"
            : $"Manual ({_audioEffectsService.ManualPreampDb:+0.0;-0.0;0.0} dB)";
    }

    #endregion

    #region Equalizer State, Preset Selection & Enable Toggle

    partial void OnIsEnabledChanged(bool value)
    {
        if (_audioEffectsService.IsEnabled != value)
        {
            _audioEffectsService.IsEnabled = value;
        }
    }

    #endregion

    #region Frequency Response Curve Calculation

    /// <summary>
    /// Computes the exact composite frequency response in dB across a logarithmic grid of frequencies for UI curve drawing.
    /// </summary>
    public float[] GetResponseCurve(int resolution = 128)
    {
        resolution = Math.Clamp(resolution, 16, 1024);
        var snapshot = _audioEffectsService.GetPipelineConfig();
        float[] freqs = new float[resolution];
        float[] gains = new float[resolution];

        float logMin = MathF.Log(20.0f);
        float logMax = MathF.Log(20000.0f);
        float step = (logMax - logMin) / (resolution - 1);

        for (int i = 0; i < resolution; i++)
        {
            freqs[i] = MathF.Exp(logMin + i * step);
        }

        CompositeEqResponseCalculator.CalculateFrequencyResponseCurve(snapshot.Bands, freqs, gains);
        return gains;
    }

    partial void OnPlaybackSpeedChanged(double value)
    {
        float clamped = (float)Math.Clamp(value, 0.25, 3.0);
        SpeedLabel = $"{clamped:0.00}x";
        UpdateSpeedPresetAppearance();

        if (Math.Abs(_audioEffectsService.PlaybackSpeed - clamped) > 0.001f)
        {
            _audioEffectsService.PlaybackSpeed = clamped;
        }
    }

    partial void OnPitchSemitonesChanged(double value)
    {
        float clamped = (float)Math.Clamp(value, -12.0, 12.0);
        PitchLabel = FormatPitchLabel(clamped);
        UpdatePitchPresetAppearance();

        if (Math.Abs(_audioEffectsService.PitchSemitones - clamped) > 0.01f)
        {
            _audioEffectsService.PitchSemitones = clamped;
        }
    }

    private void UpdateSpeedPresetAppearance()
    {
        foreach (var preset in SpeedRow1Presets.Concat(SpeedRow2Presets))
        {
            preset.Appearance = Math.Abs(PlaybackSpeed - preset.Value) < 0.01
                ? ControlAppearance.Primary
                : ControlAppearance.Secondary;
        }
    }

    private void UpdatePitchPresetAppearance()
    {
        foreach (var preset in PitchRow1Presets.Concat(PitchRow2Presets))
        {
            preset.Appearance = Math.Abs(PitchSemitones - preset.Value) < 0.1
                ? ControlAppearance.Primary
                : ControlAppearance.Secondary;
        }
    }

    private static string FormatPitchLabel(float semitones)
    {
        if (Math.Abs(semitones) < 0.05f) return "0 st";
        string sign = semitones > 0 ? "+" : "";
        return $"{sign}{semitones:0.#} st";
    }

    #endregion

    #region Playback Speed Controls & Preset Buttons

    [RelayCommand]
    private void ApplyPreset(string? presetName)
    {
        if (string.IsNullOrWhiteSpace(presetName))
        {
            return;
        }

        _audioEffectsService.ApplyPreset(presetName);
        SyncFromService();
    }

    [RelayCommand]
    private void ResetEqualizer()
    {
        _audioEffectsService.ResetEqualizer();
        SyncFromService();
    }

    [RelayCommand]
    private void TogglePreampMode()
    {
        PreampMode = PreampMode == PreampMode.Auto ? PreampMode.Manual : PreampMode.Auto;
        _audioEffectsService.PersistCurrentGains();
    }

    [RelayCommand]
    private void ResetPreamp()
    {
        ManualPreampDb = 0.0;
        if (PreampMode != PreampMode.Manual)
        {
            PreampMode = PreampMode.Manual;
        }
        _audioEffectsService.PersistCurrentGains();
    }

    [RelayCommand]
    private void ResetAll()
    {
        _audioEffectsService.ResetAll();
        SyncFromService();
    }

    // ── Speed commands ───────────────────────────────────────────────────────

    [RelayCommand]
    private void StepSpeedUp()
    {
        double next = Math.Round(PlaybackSpeed + 0.05, 2);
        PlaybackSpeed = Math.Clamp(next, 0.25, 3.0);
    }

    [RelayCommand]
    private void StepSpeedDown()
    {
        double next = Math.Round(PlaybackSpeed - 0.05, 2);
        PlaybackSpeed = Math.Clamp(next, 0.25, 3.0);
    }

    [RelayCommand]
    private void SetSpeedPreset(object? parameter)
    {
        if (parameter is AudioEffectPresetItemViewModel preset)
        {
            PlaybackSpeed = preset.Value;
        }
        else if (parameter is double d)
        {
            PlaybackSpeed = Math.Clamp(d, 0.25, 3.0);
        }
        else if (parameter is string s && double.TryParse(s, System.Globalization.NumberStyles.Any,
                     System.Globalization.CultureInfo.InvariantCulture, out double parsed))
        {
            PlaybackSpeed = Math.Clamp(parsed, 0.25, 3.0);
        }
    }

    [RelayCommand]
    private void ResetSpeed()
    {
        PlaybackSpeed = 1.0;
    }

    #endregion

    #region Pitch Controls & Semitone Preset Buttons

    // ── Pitch commands ────────────────────────────────────────────────────────

    [RelayCommand]
    private void StepPitchUp()
    {
        double next = Math.Round(PitchSemitones + 1.0, 1);
        PitchSemitones = Math.Clamp(next, -12.0, 12.0);
    }

    [RelayCommand]
    private void StepPitchDown()
    {
        double next = Math.Round(PitchSemitones - 1.0, 1);
        PitchSemitones = Math.Clamp(next, -12.0, 12.0);
    }

    [RelayCommand]
    private void SetPitchPreset(object? parameter)
    {
        if (parameter is AudioEffectPresetItemViewModel preset)
        {
            PitchSemitones = preset.Value;
        }
        else if (parameter is double d)
        {
            PitchSemitones = Math.Clamp(d, -12.0, 12.0);
        }
        else if (parameter is string s && double.TryParse(s, System.Globalization.NumberStyles.Any,
                     System.Globalization.CultureInfo.InvariantCulture, out double parsed))
        {
            PitchSemitones = Math.Clamp(parsed, -12.0, 12.0);
        }
    }

    [RelayCommand]
    private void ResetPitch()
    {
        PitchSemitones = 0.0;
    }

    #endregion

    #region Internal State Synchronization & Service Event Handlers

    // ── Internal sync ─────────────────────────────────────────────────────────

    private void OnBandGainChanged()
    {
        if (_audioEffectsService.ActivePresetName != "Custom")
        {
            _audioEffectsService.ActivePresetName = "Custom";
        }

        UpdatePreampLabel();
        SyncPresetSelection();
    }

    private void AudioEffectsService_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioEffectsService.IsEnabled) ||
            e.PropertyName == nameof(AudioEffectsService.ActivePresetName) ||
            e.PropertyName == nameof(AudioEffectsService.PreampMode) ||
            e.PropertyName == nameof(AudioEffectsService.ManualPreampDb) ||
            e.PropertyName == nameof(AudioEffectsService.ComputedAutoPreampDb))
        {
            SyncFromService();
        }
        else if (e.PropertyName == nameof(AudioEffectsService.PlaybackSpeed))
        {
            double svcSpeed = _audioEffectsService.PlaybackSpeed;
            if (Math.Abs(PlaybackSpeed - svcSpeed) > 0.001)
            {
                PlaybackSpeed = svcSpeed;
            }
        }
        else if (e.PropertyName == nameof(AudioEffectsService.PitchSemitones))
        {
            double svcPitch = _audioEffectsService.PitchSemitones;
            if (Math.Abs(PitchSemitones - svcPitch) > 0.01)
            {
                PitchSemitones = svcPitch;
            }
        }
    }

    private void SyncFromService()
    {
        IsEnabled = _audioEffectsService.IsEnabled;
        ActivePresetName = _audioEffectsService.ActivePresetName;
        PreampMode = _audioEffectsService.PreampMode;
        ManualPreampDb = _audioEffectsService.ManualPreampDb;
        UpdatePreampLabel();

        double svcSpeed = _audioEffectsService.PlaybackSpeed;
        if (Math.Abs(PlaybackSpeed - svcSpeed) > 0.001)
        {
            PlaybackSpeed = svcSpeed;
        }

        double svcPitch = _audioEffectsService.PitchSemitones;
        if (Math.Abs(PitchSemitones - svcPitch) > 0.01)
        {
            PitchSemitones = svcPitch;
        }

        foreach (var band in Bands)
        {
            band.SyncFromModel();
        }

        SyncPresetSelection();
        UpdateSpeedPresetAppearance();
        UpdatePitchPresetAppearance();
    }

    private void SyncPresetSelection()
    {
        foreach (var preset in Presets)
        {
            preset.Appearance = preset.Name == ActivePresetName
                ? ControlAppearance.Primary
                : ControlAppearance.Secondary;
        }
    }

    #endregion

    #region Resource Cleanup & Disposal

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _audioEffectsService.PersistCurrentGains();
        _audioEffectsService.PropertyChanged -= AudioEffectsService_PropertyChanged;
        foreach (var band in Bands.OfType<IDisposable>())
        {
            band.Dispose();
        }
    }

    #endregion
}

#region Nested ViewModels (AudioEffectPresetItemViewModel, EqualizerBandViewModel, EqualizerPresetViewModel)

public partial class AudioEffectPresetItemViewModel : ObservableObject
{
    public double Value { get; }
    public string Label { get; }
    public string? LocalizationKey { get; }
    public SymbolRegular? IconSymbol { get; }

    [ObservableProperty]
    private ControlAppearance appearance = ControlAppearance.Secondary;

    public AudioEffectPresetItemViewModel(double value, string label, string? localizationKey = null, SymbolRegular? iconSymbol = null)
    {
        Value = value;
        Label = label;
        LocalizationKey = localizationKey;
        IconSymbol = iconSymbol;
    }
}

public partial class EqualizerBandViewModel : ObservableObject, IDisposable
{
    private readonly EqualizerBand _band;
    private readonly AudioEffectsSettingsWindowModel _windowModel;
    private readonly Action _onGainChanged;
    private bool _isSynchronizing;

    [ObservableProperty]
    private double gain;

    [ObservableProperty]
    private string gainLabel = "0";

    [ObservableProperty]
    private double q = EqBandConfig.DefaultQ;

    [ObservableProperty]
    private string qLabel = "Q 1.4";

    public string Label => _band.Label;

    public EqualizerBandViewModel(EqualizerBand band, AudioEffectsSettingsWindowModel windowModel, Action onGainChanged)
    {
        _band = band;
        _windowModel = windowModel;
        _onGainChanged = onGainChanged;
        _band.PropertyChanged += Band_PropertyChanged;
        SyncFromModel();
    }

    partial void OnGainChanged(double value)
    {
        float normalizedGain = _windowModel.NormalizeGain((float)value);
        GainLabel = _windowModel.FormatGain(normalizedGain);

        if (_isSynchronizing)
        {
            return;
        }

        if (Math.Abs(_band.Gain - normalizedGain) > 0.01f)
        {
            _band.Gain = normalizedGain;
            _onGainChanged();
        }
    }

    partial void OnQChanged(double value)
    {
        float clampedQ = (float)Math.Clamp(value, 0.3, 4.0);
        QLabel = $"Q {clampedQ:0.#}";

        if (_isSynchronizing)
        {
            return;
        }

        if (Math.Abs(_band.Q - clampedQ) > 0.01f)
        {
            _band.Q = clampedQ;
            _onGainChanged();
        }
    }

    public void SyncFromModel()
    {
        _isSynchronizing = true;
        Gain = _band.Gain;
        GainLabel = _windowModel.FormatGain(_band.Gain);
        Q = _band.Q;
        QLabel = $"Q {_band.Q:0.#}";
        _isSynchronizing = false;
    }

    private void Band_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EqualizerBand.Gain) || e.PropertyName == nameof(EqualizerBand.Q))
        {
            SyncFromModel();
        }
    }

    public void Dispose()
    {
        _band.PropertyChanged -= Band_PropertyChanged;
    }
}

public partial class EqualizerPresetViewModel : ObservableObject
{
    public string Name { get; }
    public SymbolRegular IconSymbol { get; }

    [ObservableProperty]
    private ControlAppearance appearance = ControlAppearance.Secondary;

    public EqualizerPresetViewModel(EqualizerPreset preset)
    {
        Name = preset.Name;
        IconSymbol = Enum.TryParse<SymbolRegular>(preset.IconSymbol, out var symbol)
            ? symbol
            : SymbolRegular.Emoji24;
    }
}

#endregion
