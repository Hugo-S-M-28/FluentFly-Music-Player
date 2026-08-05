using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Models.WindowsModels;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class PresentationModelPolicyTests
{
    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 450)]
    [InlineData(2, 880)]
    public void TaskbarLayout_CharacterizesLeftCenterAndRightPositions(int position, double expectedLeft)
    {
        var model = new TaskbarWindowModel();
        var input = new TaskbarLayoutInput(1000, 48, 1, 100, 48, 84, 48, null, null);
        var options = new TaskbarLayoutOptions(true, false, 0, position, false, 0);

        TaskbarLayoutPlan plan = model.CalculateLayout(input, options);

        Assert.Equal(expectedLeft, plan.WidgetBounds.Left);
        Assert.Equal(48, plan.WidgetBounds.Height);
    }

    [Fact]
    public void TaskbarLayout_NormalizesInvalidDpiAndAvoidsReservedCenterCollisions()
    {
        var model = new TaskbarWindowModel();
        var input = new TaskbarLayoutInput(
            1000,
            48,
            double.NaN,
            200,
            48,
            84,
            48,
            new LayoutRect(0, 0, 350, 48),
            new LayoutRect(750, 0, 250, 48));
        var options = new TaskbarLayoutOptions(true, true, 0, 1, true, 1);

        TaskbarLayoutPlan plan = model.CalculateLayout(input, options);
        LayoutRect group = plan.WidgetBounds.Union(plan.VisualizerBounds);

        Assert.True(group.Left >= 350);
        Assert.True(group.Right <= 750);
    }

    [Fact]
    public void ColorPicker_NormalizesHsvAndNonFiniteOrZeroDimensions()
    {
        var red = ColorPickerControlModel.HsvToRgba(720, 2, 2);
        ColorPickerThumbLayout layout = ColorPickerControlModel.CalculateThumbLayout(
            double.NaN,
            double.PositiveInfinity,
            -1,
            999,
            0,
            double.NaN,
            -10,
            0);

        Assert.Equal((byte)255, red.R);
        Assert.Equal((byte)0, red.G);
        Assert.Equal((byte)0, red.B);
        Assert.Equal(new LayoutInsets(-8, -8, 0, 0), layout.SaturationValue);
        Assert.Equal(-4, layout.Hue.Top);
        Assert.Equal(-4, layout.Alpha.Top);
    }

    [Theory]
    [InlineData("#123456", 0x12, 0x34, 0x56, 0xFF)]
    [InlineData("#80123456", 0x12, 0x34, 0x56, 0x80)]
    public void ColorPicker_PreservesRgbAndArgbHexContracts(
        string hex,
        byte red,
        byte green,
        byte blue,
        byte alpha)
    {
        Assert.True(ColorPickerControlModel.TryParseHex(hex, out RgbaColor parsed));
        Assert.Equal(new RgbaColor(red, green, blue, alpha), parsed);
        Assert.Equal(hex, ColorPickerControlModel.ToHex(parsed));
    }

    [Fact]
    public void SettingsWindow_ClampsScrollAndViewportCalculations()
    {
        Assert.Equal(0, SettingsWindowModel.CalculateScrollOffset(double.NaN, 120, 500));
        Assert.Equal(500, SettingsWindowModel.CalculateScrollOffset(490, -120, 500));
        Assert.Equal(120, SettingsWindowModel.CalculateViewportHeight(double.NaN));
        Assert.Equal(192, SettingsWindowModel.CalculateViewportHeight(200));
    }

    [Fact]
    public void ManageLibrary_NormalizesTrailingSeparatorsAndRejectsCaseInsensitiveDuplicates()
    {
        var model = new ManageLibraryWindowModel();

        bool canAdd = model.CanAddPath(
            "  \"C:\\Music\\\"  ",
            ["c:\\music"],
            out string normalized);

        Assert.False(canAdd);
        Assert.Equal("C:\\Music", normalized);
        Assert.False(model.TryNormalizePath("  ", out _));
    }

    [Fact]
    public void EqualizerAndSettingsLimitsClampImportedOutOfRangeValues()
    {
        var equalizer = new EqualizerWindowModel();
        var visualizer = new TaskbarVisualizerPageModel();
        var settings = new UserSettings
        {
            LibraryGridItemSize = double.MaxValue,
            TaskbarVisualizerBarCount = int.MinValue
        };
        settings.CompleteInitialization([]);

        Assert.Equal(equalizer.MinGain, equalizer.NormalizeGain(float.NegativeInfinity));
        Assert.Equal(equalizer.MaxGain, equalizer.NormalizeGain(float.PositiveInfinity));
        Assert.Equal(visualizer.MinimumBarCount, settings.TaskbarVisualizerBarCount);
        Assert.Equal(new LibraryPageModel().MaximumGridItemSize, settings.LibraryGridItemSize);
    }
}
