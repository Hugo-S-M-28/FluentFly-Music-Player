using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Views.Controls;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class ColorPickerControlLifecycleTests
{
    [Fact]
    public void Constructor_AllowsHostToInjectDataContextAfterInitializeComponent()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var control = new ColorPickerControl();
                Assert.Null(control.DataContext);

                var viewModel = new ColorPickerControlViewModel(
                    new StrongReferenceMessenger(),
                    new ColorPickerControlModel());
                control.DataContext = viewModel;

                Assert.Same(viewModel, control.DataContext);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
    }
}
