using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;

namespace FluentFlyoutWPF.Services.Audio;

#region Domain Models & Equalizer Band Definitions

/// <summary>
/// Defines a single equalizer frequency band with its center frequency, bandwidth, Q factor, and gain.
/// </summary>
public class EqualizerBand : INotifyPropertyChanged
{
    private float _gain;
    private float _q = EqBandConfig.DefaultQ;

    public float Frequency { get; set; }
    public float Bandwidth { get; set; } = 1.0f;
    public string Label { get; set; } = string.Empty;

    public float Q
    {
        get => _q;
        set
        {
            float clamped = Math.Clamp(value, 0.3f, 4.0f);
            if (Math.Abs(_q - clamped) > 0.01f)
            {
                _q = clamped;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Q)));
            }
        }
    }

    public float Gain
    {
        get => _gain;
        set
        {
            float normalizedGain = AudioEffectsService.NormalizeGain(value);
            if (Math.Abs(_gain - normalizedGain) > 0.01f)
            {
                _gain = normalizedGain;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Gain)));
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// Defines an EQ preset with a name and gain values for each band.
/// </summary>
public class EqualizerPreset
{
    public string Name { get; set; } = string.Empty;
    public string IconSymbol { get; set; } = string.Empty;
    public float[] Gains { get; set; } = Array.Empty<float>();
}

#endregion

/// <summary>
/// Singleton service that manages audio effects (equalizer, speed, pitch, preamp) state and presets.
/// Generates atomic, immutable DSP configuration snapshots (AudioPipelineConfig) for lock-free audio processing.
/// </summary>
public sealed class AudioEffectsService : INotifyPropertyChanged, IDisposable
{
    #region DSP Pipeline State & Service Initialization

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly ISettingsService _settingsService;

    private bool _isEnabled;
    private string _activePresetName = "Normal";
    private bool _isApplyingPreset;
    private float _playbackSpeed = 1.0f;
    private float _pitchSemitones = 0.0f;
    private PreampMode _preampMode = PreampMode.Manual;
    private float _manualPreampDb = 0.0f;
    private float _computedAutoPreampDb = 0.0f;
    private float _safetyMarginDb = 0.0f;
    private System.Windows.Threading.DispatcherTimer? _debounceTimer;

    private AudioPipelineConfig _currentSnapshot;

    public AudioEffectsService(ISettingsService settingsService)
    {
        _settingsService = settingsService;
        LoadFromSettings();
        InitDebounceTimer();

        // Initialize 10 standard ISO 1-octave EQ bands (31Hz to 16kHz)
        Bands = new EqualizerBand[]
        {
            new() { Frequency = 31,    Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "31"  },
            new() { Frequency = 63,    Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "63"  },
            new() { Frequency = 125,   Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "125" },
            new() { Frequency = 250,   Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "250" },
            new() { Frequency = 500,   Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "500" },
            new() { Frequency = 1000,  Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "1K"  },
            new() { Frequency = 2000,  Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "2K"  },
            new() { Frequency = 4000,  Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "4K"  },
            new() { Frequency = 8000,  Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "8K"  },
            new() { Frequency = 16000, Bandwidth = 1.0f, Q = EqBandConfig.DefaultQ, Gain = 0, Label = "16K" },
        };

        foreach (var band in Bands)
        {
            band.PropertyChanged += OnBandPropertyChanged;
        }

        // Initialize standard presets
        Presets = new List<EqualizerPreset>
        {
            new() { Name = "Normal",        IconSymbol = "Emoji24",               Gains = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0] },
            new() { Name = "Custom",        IconSymbol = "SoundWaveCircle24",     Gains = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0] },
            new() { Name = "Bass Boost",    IconSymbol = "Speaker224",            Gains = [6, 5, 4, 2, 1, 0, 0, 0, 0, 0] },
            new() { Name = "Pop",           IconSymbol = "MusicNote224",          Gains = [-1, 1, 4, 5, 4, 1, -1, -2, -2, -1] },
            new() { Name = "Rock",          IconSymbol = "MusicNote124",          Gains = [5, 4, 3, 1, -1, -1, 1, 3, 4, 5] },
            new() { Name = "Heavy metal",   IconSymbol = "TopSpeed24",            Gains = [4, 3, 0, -2, -3, -2, 1, 3, 4, 5] },
            new() { Name = "Jazz",          IconSymbol = "HeadphonesSoundWave24", Gains = [0, 0, 0, 2, 4, 4, 2, 1, 2, 3] },
            new() { Name = "Folk",          IconSymbol = "Leaf24",                Gains = [0, 0, 0, 0, 1, 2, 3, 4, 2, 0] },
            new() { Name = "R&B",           IconSymbol = "Heart24",               Gains = [3, 5, 4, 1, -1, -1, 2, 3, 4, 5] },
            new() { Name = "Electrónica",   IconSymbol = "Flash24",               Gains = [4, 3, 1, 0, -2, -1, 0, 2, 4, 5] },
            new() { Name = "HipHop",        IconSymbol = "Speaker224",            Gains = [5, 4, 1, 3, -1, -1, 1, -1, 2, 3] },
            new() { Name = "Reguetón",      IconSymbol = "Fire24",                Gains = [5, 4, 3, 0, -1, -1, 0, 2, 3, 4] },
            new() { Name = "Sonido latino", IconSymbol = "DrinkMargarita24",      Gains = [4, 3, 0, 0, -1, -1, 2, 3, 4, 5] }
        };

        // Initialize snapshot
        _currentSnapshot = BuildPipelineConfig();

        Logger.Info($"AudioEffectsService initialized with {Bands.Length} bands and {Presets.Count} presets");

        if (_activePresetName == "Custom")
        {
            ApplyCustomPreset();
        }
        else if (_activePresetName != "Normal")
        {
            ApplyPreset(_activePresetName);
        }
        else
        {
            UpdateSnapshot();
        }
    }

    private void LoadFromSettings()
    {
        _isEnabled = _settingsService.Current.EqualizerEnabled;
        _activePresetName = _settingsService.Current.ActiveEqPresetName;
        _playbackSpeed = Math.Clamp(_settingsService.Current.PlaybackSpeed, 0.25f, 3.0f);
        _pitchSemitones = Math.Clamp(_settingsService.Current.PlaybackPitchSemitones, -12.0f, 12.0f);
        _preampMode = _settingsService.Current.EqualizerPreampMode == 0 ? PreampMode.Auto : PreampMode.Manual;
        _manualPreampDb = Math.Clamp(_settingsService.Current.EqualizerManualPreampDb, -12.0f, 12.0f);
    }

    private void InitDebounceTimer()
    {
        _debounceTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _debounceTimer.Tick += DebounceTimerOnTick;
    }

    #endregion

    #region Equalizer Filter Calculation & BiQuad Bands State

    /// <summary>
    /// The 10 frequency bands of the equalizer (31Hz to 16kHz).
    /// </summary>
    public EqualizerBand[] Bands { get; }

    /// <summary>
    /// Available EQ presets.
    /// </summary>
    public List<EqualizerPreset> Presets { get; }

    /// <summary>
    /// Whether the equalizer processing is enabled.
    /// </summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled != value)
            {
                _isEnabled = value;
                _settingsService.Current.EqualizerEnabled = value;
                UpdateSnapshot();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEnabled)));
                Logger.Info($"Equalizer {(value ? "enabled" : "disabled")}");
                PersistCurrentGains();
            }
        }
    }

    /// <summary>
    /// Name of the currently active preset.
    /// </summary>
    public string ActivePresetName
    {
        get => _activePresetName;
        set
        {
            if (_activePresetName != value)
            {
                _activePresetName = value;
                _settingsService.Current.ActiveEqPresetName = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ActivePresetName)));
            }
        }
    }

    /// <summary>
    /// The equalizer operates in half-decibel increments. Keeping the rule in the
    /// model also repairs old persisted values that predate the slider snapping.
    /// </summary>
    internal static float NormalizeGain(float gain)
    {
        float clampedGain = Math.Clamp(gain, -12f, 12f);
        return MathF.Round(clampedGain * 2f, MidpointRounding.AwayFromZero) / 2f;
    }

    #endregion

    #region Auto-Preamp Headroom & Gain Normalization

    /// <summary>
    /// Mode for preamp attenuation (Auto calculation based on composite frequency response or Manual).
    /// </summary>
    public PreampMode PreampMode
    {
        get => _preampMode;
        set
        {
            if (_preampMode != value)
            {
                _preampMode = value;
                _settingsService.Current.EqualizerPreampMode = (int)value;
                UpdateSnapshot();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PreampMode)));
                _debounceTimer?.Stop();
                _debounceTimer?.Start();
            }
        }
    }

    /// <summary>
    /// User-defined manual preamp gain in dB (-12 to +12 dB).
    /// </summary>
    public float ManualPreampDb
    {
        get => _manualPreampDb;
        set
        {
            float clamped = Math.Clamp(value, -12.0f, 12.0f);
            if (Math.Abs(_manualPreampDb - clamped) > 0.01f)
            {
                _manualPreampDb = clamped;
                _settingsService.Current.EqualizerManualPreampDb = clamped;
                UpdateSnapshot();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ManualPreampDb)));
                _debounceTimer?.Stop();
                _debounceTimer?.Start();
            }
        }
    }

    /// <summary>
    /// Automatically calculated headroom attenuation in dB based on composite frequency response.
    /// </summary>
    public float ComputedAutoPreampDb => _computedAutoPreampDb;

    /// <summary>
    /// Safety margin in dB added to auto-preamp attenuation (default 1.0 dB).
    /// </summary>
    public float SafetyMarginDb
    {
        get => _safetyMarginDb;
        set
        {
            float clamped = Math.Clamp(value, 0.0f, 6.0f);
            if (Math.Abs(_safetyMarginDb - clamped) > 0.01f)
            {
                _safetyMarginDb = clamped;
                UpdateSnapshot();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SafetyMarginDb)));
            }
        }
    }

    #endregion

    #region Speed & Pitch Real-Time DSP Parameters

    /// <summary>
    /// Playback speed multiplier (0.25x to 3.0x; 1.0 = normal).
    /// </summary>
    public float PlaybackSpeed
    {
        get => _playbackSpeed;
        set
        {
            float clamped = Math.Clamp(value, 0.25f, 3.0f);
            if (Math.Abs(_playbackSpeed - clamped) > 0.001f)
            {
                _playbackSpeed = clamped;
                _settingsService.Current.PlaybackSpeed = clamped;
                UpdateSnapshot();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlaybackSpeed)));
                Logger.Info($"Playback speed set to {clamped:0.00}x");
            }
        }
    }

    /// <summary>
    /// Pitch offset in semitones (-12 to +12; 0 = original pitch).
    /// Positive = higher pitch (agudo), negative = lower pitch (grave).
    /// </summary>
    public float PitchSemitones
    {
        get => _pitchSemitones;
        set
        {
            float clamped = Math.Clamp(value, -12.0f, 12.0f);
            if (Math.Abs(_pitchSemitones - clamped) > 0.01f)
            {
                _pitchSemitones = clamped;
                _settingsService.Current.PlaybackPitchSemitones = clamped;
                UpdateSnapshot();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PitchSemitones)));
                Logger.Info($"Pitch set to {clamped:+0.#;-0.#;0} semitones");
            }
        }
    }

    #endregion

    #region Immutable DSP Pipeline Configuration Snapshots

    /// <summary>
    /// Gets the current immutable audio pipeline configuration snapshot for lock-free audio processing.
    /// </summary>
    public AudioPipelineConfig GetPipelineConfig() => Volatile.Read(ref _currentSnapshot);

    /// <summary>
    /// Builds and atomically updates the DSP pipeline configuration snapshot.
    /// </summary>
    public void UpdateSnapshot()
    {
        var config = BuildPipelineConfig();
        Volatile.Write(ref _currentSnapshot, config);
    }

    private AudioPipelineConfig BuildPipelineConfig()
    {
        var bandConfigs = new EqBandConfig[Bands.Length];
        for (int i = 0; i < Bands.Length; i++)
        {
            var b = Bands[i];
            bandConfigs[i] = new EqBandConfig(
                b.Frequency,
                b.Bandwidth,
                b.Q,
                b.Gain,
                IsEnabled);
        }

        // Calculate dynamic Auto-Preamp headroom based on composite frequency response
        _computedAutoPreampDb = CompositeEqResponseCalculator.CalculateAutoPreampDb(bandConfigs, _safetyMarginDb);

        return new AudioPipelineConfig
        {
            PreampMode = _preampMode,
            ManualPreampDb = _manualPreampDb,
            AutoPreampDb = _computedAutoPreampDb,
            SafetyMarginDb = _safetyMarginDb,
            EqualizerEnabled = _isEnabled,
            PlaybackSpeed = _playbackSpeed,
            PitchSemitones = _pitchSemitones,
            Bands = bandConfigs
        };
    }

    #endregion

    #region Factory Preset Library & Custom Preset Persistence

    public void ApplyCustomPreset()
    {
        _isApplyingPreset = true;
        var savedGains = _settingsService.Current.EqualizerGains;
        if (savedGains != null && savedGains.Length == Bands.Length)
        {
            for (int i = 0; i < Bands.Length; i++)
            {
                Bands[i].Gain = savedGains[i];
            }
        }
        _isApplyingPreset = false;
        ActivePresetName = "Custom";
        UpdateSnapshot();
        PersistCurrentGains();
    }

    private void OnBandPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if ((e.PropertyName == nameof(EqualizerBand.Gain) || e.PropertyName == nameof(EqualizerBand.Q)) && !_isApplyingPreset)
        {
            if (ActivePresetName != "Custom" && e.PropertyName == nameof(EqualizerBand.Gain))
            {
                ActivePresetName = "Custom";
            }

            UpdateSnapshot();
            _debounceTimer?.Stop();
            _debounceTimer?.Start();
        }
    }

    public void PersistCurrentGains()
    {
        _debounceTimer?.Stop();

        if (ActivePresetName == "Custom")
        {
            var savedGains = new float[Bands.Length];
            for (int i = 0; i < Bands.Length; i++)
            {
                savedGains[i] = NormalizeGain(Bands[i].Gain);
            }

            _settingsService.Current.EqualizerGains = savedGains;
        }

        _settingsService.Current.ActiveEqPresetName = ActivePresetName;
        _settingsService.Current.EqualizerEnabled = IsEnabled;
        _settingsService.Current.EqualizerPreampMode = (int)_preampMode;
        _settingsService.Current.EqualizerManualPreampDb = _manualPreampDb;
        _settingsService.Save();
    }

    /// <summary>
    /// Apply a preset by name — sets all band gains to the preset values.
    /// </summary>
    public void ApplyPreset(string presetName)
    {
        if (string.Equals(presetName, "Custom", StringComparison.Ordinal))
        {
            ApplyCustomPreset();
            return;
        }

        var preset = Presets.Find(p => p.Name == presetName);
        if (preset == null || preset.Gains.Length != Bands.Length) return;

        _isApplyingPreset = true;
        for (int i = 0; i < Math.Min(Bands.Length, preset.Gains.Length); i++)
        {
            Bands[i].Gain = preset.Gains[i];
        }
        _isApplyingPreset = false;

        ActivePresetName = presetName;
        UpdateSnapshot();
        Logger.Info($"Applied EQ preset: {presetName}");
        PersistCurrentGains();
    }

    private void DebounceTimerOnTick(object? sender, EventArgs e)
    {
        _debounceTimer?.Stop();
        PersistCurrentGains();
    }

    #endregion

    #region Parameter Reset & Flatline Operations

    /// <summary>
    /// Resets all audio effects (Equalizer to Flat, Speed to 1.0x, Pitch to 0 semitones).
    /// </summary>
    public void ResetAll()
    {
        ResetEqualizer();
        ResetSpeed();
        ResetPitch();
    }

    /// <summary>
    /// Reset all bands to flat (0 dB gain).
    /// </summary>
    public void Reset()
    {
        ResetEqualizer();
    }

    /// <summary>
    /// Reset all bands to flat (0 dB gain).
    /// </summary>
    public void ResetEqualizer()
    {
        ApplyPreset("Normal");
    }

    /// <summary>
    /// Reset playback speed to 1.0x (normal).
    /// </summary>
    public void ResetSpeed()
    {
        PlaybackSpeed = 1.0f;
        _settingsService.Save();
    }

    /// <summary>
    /// Reset pitch to 0 semitones (original).
    /// </summary>
    public void ResetPitch()
    {
        PitchSemitones = 0.0f;
        _settingsService.Save();
    }

    #endregion

    #region Resource Teardown & Settings Persistence Lifecycle

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Disposes resources - unsubscribes from band PropertyChanged events to prevent memory leaks.
    /// </summary>
    public void Dispose()
    {
        _debounceTimer?.Stop();
        if (_debounceTimer is not null)
        {
            _debounceTimer.Tick -= DebounceTimerOnTick;
        }
        foreach (var band in Bands)
        {
            band.PropertyChanged -= OnBandPropertyChanged;
        }
    }

    #endregion
}
