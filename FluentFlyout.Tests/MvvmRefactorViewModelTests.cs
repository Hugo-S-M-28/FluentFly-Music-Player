using System.Windows;
using System.Windows.Media;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using Xunit;
using CommunityToolkit.Mvvm.Messaging;

namespace FluentFlyout.Tests;

public sealed class LockWindowViewModelTests
{
    [Fact]
    public void UpdateState_ExposesVisualTargetsFromSettingsAndLockState()
    {
        var settings = new FakeSettingsService();
        settings.Current.LockKeysBoldUi = true;
        settings.Current.LockKeysAnimated = true;
        var viewModel = new LockWindowViewModel(settings, new LockWindowModel());

        viewModel.UpdateState("Caps Lock On", true);

        Assert.Equal("Caps Lock On", viewModel.StatusText);
        Assert.True(viewModel.IsLockOn);
        Assert.Equal(FontWeights.Medium, viewModel.StatusFontWeight);
        Assert.Equal(1, viewModel.IndicatorOpacity);
        Assert.Equal(60, viewModel.IndicatorWidth);
        Assert.Equal(0, viewModel.ShackleAngle);
        Assert.True(viewModel.UseAnimation);
    }

    [Fact]
    public void UpdateState_ExposesOffTargetsWithoutAnimation()
    {
        var settings = new FakeSettingsService();
        settings.Current.LockKeysBoldUi = false;
        settings.Current.LockKeysAnimated = false;
        var viewModel = new LockWindowViewModel(settings, new LockWindowModel());

        viewModel.UpdateState("Num Lock Off", false);

        Assert.False(viewModel.IsLockOn);
        Assert.Equal(FontWeights.Normal, viewModel.StatusFontWeight);
        Assert.Equal(0.2, viewModel.IndicatorOpacity);
        Assert.Equal(36, viewModel.IndicatorWidth);
        Assert.Equal(25, viewModel.ShackleAngle);
        Assert.False(viewModel.UseAnimation);
    }
}

public sealed class NextUpWindowViewModelTests
{
    [Fact]
    public void Configure_ClampsLongContentAndExposesPresentation()
    {
        var viewModel = new NextUpWindowViewModel(
            new FakeSettingsService(),
            new NextUpWindowModel());
        var presentation = new NextUpPresentation(
            new string('T', 500),
            new string('A', 500),
            null,
            NextUpDisplayMode.UpNext,
            "Up next:",
            null);

        viewModel.Configure(presentation);

        Assert.Equal(960, viewModel.WindowWidth);
        Assert.Equal(50, viewModel.Layout.MinimumHeight);
        Assert.True(viewModel.Layout.TextColumnMaxWidth > 0);
        Assert.Equal(presentation.Title, viewModel.Title);
        Assert.Equal(presentation.Artist, viewModel.Artist);
        Assert.Equal(NextUpDisplayMode.UpNext, viewModel.DisplayMode);
        Assert.Equal(Visibility.Visible, viewModel.PlaceholderVisibility);
    }

    [Fact]
    public void Configure_AppliesReadableAccentToAllPresentationBrushes()
    {
        var viewModel = new NextUpWindowViewModel(
            new FakeSettingsService(),
            new NextUpWindowModel());
        var presentation = new NextUpPresentation(
            "Title",
            "Artist",
            null,
            NextUpDisplayMode.NowPlaying,
            "Now playing:",
            new SolidColorBrush(Colors.DeepSkyBlue));

        viewModel.Configure(presentation);

        Assert.Equal("Now playing:", viewModel.HeaderText);
        Assert.Same(viewModel.IconForeground, viewModel.HeaderForeground);
        Assert.Same(viewModel.IconForeground, viewModel.PlaceholderForeground);
    }
}

public sealed class ColorPickerStateViewModelTests
{
    [Fact]
    public void InvalidHex_DoesNotCorruptCurrentColor()
    {
        var viewModel = new ColorPickerControlViewModel(new StrongReferenceMessenger(), new ColorPickerControlModel());
        viewModel.Load("#FF0000");
        Color original = viewModel.CurrentColor;

        viewModel.LocalColorHex = "invalid";

        Assert.Equal(original, viewModel.CurrentColor);
        Assert.Equal("invalid", viewModel.LocalColorHex);
    }

    [Fact]
    public void Cancel_RestoresOriginalColorAndRaisesRequest()
    {
        var viewModel = new ColorPickerControlViewModel(new StrongReferenceMessenger(), new ColorPickerControlModel());
        viewModel.Load("#123456");
        viewModel.SetHue(0.5);
        bool requested = false;
        viewModel.CancelRequested += (_, _) => requested = true;

        viewModel.CancelCommand.Execute(null);

        Assert.True(requested);
        Assert.Equal("#123456", viewModel.LocalColorHex);
        Assert.Equal(Color.FromRgb(0x12, 0x34, 0x56), viewModel.CurrentColor);
    }

    [Fact]
    public void Confirm_RaisesCurrentHex()
    {
        var viewModel = new ColorPickerControlViewModel(new StrongReferenceMessenger(), new ColorPickerControlModel());
        viewModel.Load("#80402010");
        string? confirmed = null;
        viewModel.ConfirmRequested += (_, value) => confirmed = value;

        viewModel.ConfirmCommand.Execute(null);

        Assert.Equal("#80402010", confirmed);
    }

    [Fact]
    public void ModelInitialColor_AndInteractionBounds_AreOwnedByTheViewModel()
    {
        var viewModel = new ColorPickerControlViewModel(
            new StrongReferenceMessenger(),
            new ColorPickerControlModel(0x12, 0x34, 0x56, 0x80));

        Assert.Equal("#80123456", viewModel.LocalColorHex);

        viewModel.UpdateSaturationValueBounds(200, 100);
        viewModel.UpdateHueBounds(100);
        viewModel.UpdateAlphaBounds(100);
        viewModel.SetSaturationValue(0.25, 0.75);
        viewModel.SetHue(0.5);
        viewModel.SetAlpha(0.5);

        Assert.Equal(new Thickness(42, 67, 0, 0), viewModel.SaturationValueThumbMargin);
        Assert.Equal(new Thickness(0, 46, 0, 0), viewModel.HueThumbMargin);
        Assert.Equal(new Thickness(0, 46, 0, 0), viewModel.AlphaThumbMargin);
    }
}

[Collection("TaskbarViewModels")]
public sealed class TaskbarWindowLayoutViewModelTests
{
    [Fact]
    public async Task UpdatePlaybackAsync_ExposesBackdropBeforeRequestingVisualRefresh()
    {
        var settings = new FakeSettingsService();
        settings.Current.TaskbarWidgetEnabled = true;
        using var viewModel = CreateViewModel(settings);
        var image = new System.Windows.Media.Imaging.BitmapImage();
        ImageSource? backdropObservedByView = null;
        viewModel.PlaybackVisualRefreshRequested += (_, _) =>
            backdropObservedByView = viewModel.BackdropImage;

        await viewModel.UpdatePlaybackAsync("Track", "Artist", image, null);

        Assert.Same(image, viewModel.BackdropImage);
        Assert.Same(image, backdropObservedByView);
    }

    [Fact]
    public void CalculateLayout_LeftPaddingUsesNativeWidgetBoundary()
    {
        var settings = new FakeSettingsService();
        settings.Current.TaskbarWidgetEnabled = true;
        settings.Current.TaskbarWidgetPosition = 0;
        settings.Current.TaskbarWidgetPadding = true;
        settings.Current.TaskbarVisualizerEnabled = false;
        using var viewModel = CreateViewModel(settings);

        TaskbarLayoutPlan plan = viewModel.CalculateLayout(new TaskbarLayoutInput(
            1000,
            48,
            1,
            200,
            40,
            160,
            40,
            new LayoutRect(0, 0, 100, 48),
            null));

        Assert.Equal(new LayoutRect(102, 0, 200, 48), plan.WidgetBounds);
        Assert.True(plan.VisualizerBounds.IsEmpty);
    }

    [Fact]
    public void CalculateLayout_RightPositionUsesTrayAndManualPadding()
    {
        var settings = new FakeSettingsService();
        settings.Current.TaskbarWidgetEnabled = true;
        settings.Current.TaskbarWidgetPosition = 2;
        settings.Current.TaskbarWidgetManualPadding = 5;
        settings.Current.TaskbarVisualizerEnabled = false;
        using var viewModel = CreateViewModel(settings);

        TaskbarLayoutPlan plan = viewModel.CalculateLayout(new TaskbarLayoutInput(
            1000,
            48,
            1,
            200,
            40,
            160,
            40,
            null,
            new LayoutRect(900, 0, 100, 48)));

        Assert.Equal(new LayoutRect(704, 0, 200, 48), plan.WidgetBounds);
    }

    [Fact]
    public void CalculateLayout_VisualizerKeepsItsOwnWidthAndMatchesWidgetHeight()
    {
        var settings = new FakeSettingsService();
        settings.Current.TaskbarWidgetEnabled = true;
        settings.Current.TaskbarVisualizerEnabled = true;
        settings.Current.TaskbarVisualizerPosition = 1;
        using var viewModel = CreateViewModel(settings);

        TaskbarLayoutPlan plan = viewModel.CalculateLayout(new TaskbarLayoutInput(
            1000,
            48,
            1,
            200,
            40,
            84,
            40,
            null,
            null));

        Assert.Equal(200, plan.WidgetBounds.Width);
        Assert.Equal(84, plan.VisualizerBounds.Width);
        Assert.Equal(plan.WidgetBounds.Height, plan.VisualizerBounds.Height);
    }

    private static TaskbarWindowViewModel CreateViewModel(FakeSettingsService settings)
    {
        var widget = new TaskbarWidgetControlViewModel(
            new FakePlaybackService(),
            new FakePlaybackSourceResolver(),
            settings,
            new StrongReferenceMessenger(),
            new TestUiScheduler(),
            new TestUiDispatcher(),
            new TestFlyoutAnimationService(),
            new TaskbarWidgetControlModel());
        var visualizer = new TaskbarVisualizerControlViewModel(
            new TestAppNavigationService(),
            settings,
            new StrongReferenceMessenger(),
            new TaskbarVisualizerControlModel());
        return new TaskbarWindowViewModel(
            settings,
            new MonitorService(),
            widget,
            visualizer,
            TimeProvider.System,
            new StrongReferenceMessenger(),
            new TaskbarWindowModel());
    }
}
