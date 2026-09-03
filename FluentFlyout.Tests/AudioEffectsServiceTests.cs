using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Services.Audio;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using Wpf.Ui.Controls;
using Xunit;

namespace FluentFlyout.Tests;

public class AudioEffectsServiceTests
{
    [Fact]
    public void BandGainChange_PersistsCompleteGainsArray()
    {
        UserSettings settings = CreateIsolatedSettings();
        AudioEffectsService service = CreateFreshService(settings);

        service.Bands[0].Gain = 3.5f;
        service.PersistCurrentGains();

        Assert.Equal(10, settings.EqualizerGains.Length);
        Assert.Equal(3.5f, settings.EqualizerGains[0]);
        Assert.Equal("Custom", settings.ActiveEqPresetName);
    }

    [Theory]
    [InlineData(0.2f, 0f)]
    [InlineData(0.3f, 0.5f)]
    [InlineData(1.7f, 1.5f)]
    [InlineData(-0.3f, -0.5f)]
    [InlineData(12.8f, 12f)]
    public void BandGainChange_UsesHalfDecibelSteps(float requestedGain, float expectedGain)
    {
        UserSettings settings = CreateIsolatedSettings();
        AudioEffectsService service = CreateFreshService(settings);

        service.Bands[0].Gain = requestedGain;
        service.PersistCurrentGains();

        Assert.Equal(expectedGain, service.Bands[0].Gain);
        Assert.Equal(expectedGain, settings.EqualizerGains[0]);
    }

    [Fact]
    public void Presets_UseValidAndDistinctIcons()
    {
        AudioEffectsService service = CreateFreshService(CreateIsolatedSettings());

        EqualizerPreset customPreset = Assert.Single(service.Presets, preset => preset.Name == "Custom");
        Assert.True(Enum.TryParse<SymbolRegular>(customPreset.IconSymbol, out SymbolRegular customSymbol));
        Assert.Equal(SymbolRegular.SoundWaveCircle24, customSymbol);
        Assert.Equal(SymbolRegular.SoundWaveCircle24, new EqualizerPresetViewModel(customPreset).IconSymbol);
    }

    [Fact]
    public void ApplyPreset_PersistsPresetNameWithoutOverwritingCustomGains()
    {
        UserSettings settings = CreateIsolatedSettings();
        settings.EqualizerGains = [2, 1, 0, -1, -2, 2, 1, 0, -1, -2];
        AudioEffectsService service = CreateFreshService(settings);

        service.ApplyPreset("Rock");

        Assert.Equal("Rock", settings.ActiveEqPresetName);
        Assert.Equal(new float[] { 2, 1, 0, -1, -2, 2, 1, 0, -1, -2 }, settings.EqualizerGains);
        Assert.Equal(
            new float[] { 5, 4, 3, 1, -1, -1, 1, 3, 4, 5 },
            service.Bands.Select(band => band.Gain));
    }

    [Fact]
    public void Reset_PersistsNormalPresetAndFlatGains()
    {
        UserSettings settings = CreateIsolatedSettings();
        AudioEffectsService service = CreateFreshService(settings);

        service.ApplyPreset("Rock");
        service.Reset();

        Assert.Equal("Normal", settings.ActiveEqPresetName);
        Assert.All(settings.EqualizerGains, gain => Assert.Equal(0f, gain));
    }

    [Fact]
    public void CustomPreset_SurvivesSwitchingToOtherPresets()
    {
        UserSettings settings = CreateIsolatedSettings();
        settings.EqualizerGains = [5, 4, 3, 2, 1, 0, -1, -2, -3, -4];
        AudioEffectsService service = CreateFreshService(settings);

        service.ApplyPreset("Pop");
        service.ApplyPreset("Custom");

        Assert.Equal("Custom", service.ActivePresetName);
        Assert.Equal(settings.EqualizerGains, service.Bands.Select(band => band.Gain));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(0.01, "0")]
    [InlineData(-0.01, "0")]
    [InlineData(3, "+3")]
    [InlineData(-3, "-3")]
    [InlineData(2.5, "+2.5")]
    public void GainLabel_FormatsZeroAndSignsCorrectly(double gain, string expected)
    {
        Assert.Equal(expected, new AudioEffectsSettingsWindowModel().FormatGain(gain));
    }

    [Fact]
    public void ManualPreampDb_PersistsToSettings()
    {
        UserSettings settings = CreateIsolatedSettings();
        AudioEffectsService service = CreateFreshService(settings);

        service.ManualPreampDb = 3.5f;
        Assert.Equal(3.5f, settings.EqualizerManualPreampDb);

        service.PersistCurrentGains();
        Assert.Equal(3.5f, settings.EqualizerManualPreampDb);
    }

    [Fact]
    public void PreampMode_PersistsToSettings()
    {
        UserSettings settings = CreateIsolatedSettings();
        AudioEffectsService service = CreateFreshService(settings);

        service.PreampMode = PreampMode.Auto;
        Assert.Equal((int)PreampMode.Auto, settings.EqualizerPreampMode);

        service.PersistCurrentGains();
        Assert.Equal((int)PreampMode.Auto, settings.EqualizerPreampMode);

        service.PreampMode = PreampMode.Manual;
        Assert.Equal((int)PreampMode.Manual, settings.EqualizerPreampMode);
    }

    [Fact]
    public void LoadFromSettings_RestoresPreampAndMode()
    {
        UserSettings settings = CreateIsolatedSettings();
        settings.EqualizerManualPreampDb = -4.5f;
        settings.EqualizerPreampMode = (int)PreampMode.Auto;

        AudioEffectsService service = CreateFreshService(settings);

        Assert.Equal(-4.5f, service.ManualPreampDb);
        Assert.Equal(PreampMode.Auto, service.PreampMode);
    }

    private static UserSettings CreateIsolatedSettings()
    {
        var settings = new UserSettings
        {
            EqualizerEnabled = true,
            ActiveEqPresetName = "Custom",
            EqualizerGains = new float[10]
        };
        settings.CompleteInitialization();
        return settings;
    }

    private static AudioEffectsService CreateFreshService(UserSettings settings)
    {
        return new AudioEffectsService(new TestSettingsService(settings));
    }

    private sealed class TestSettingsService(UserSettings settings) : ISettingsService
    {
        public UserSettings Current { get; } = settings;
        public void Save() { }
    }
}
