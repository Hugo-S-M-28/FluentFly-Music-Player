using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class LifecycleCollectionTests
{
    [Fact]
    public void ColorPicker_AfterDeactivate_IsCollectable()
    {
        var messenger = new StrongReferenceMessenger();
        WeakReference reference = CreateColorPickerReference(messenger);

        ForceCollection();

        Assert.False(reference.IsAlive);
    }

    [Fact]
    public void StatefulControlScopes_AreCollectableAfterTwentyActivationCycles()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IMessenger, StrongReferenceMessenger>();
        services.AddSingleton<ISettingsService, FakeSettingsService>();
        services.AddSingleton<IAppNavigationService, TestAppNavigationService>();
        services.AddScoped<TaskbarVisualizerControlModel>();
        services.AddScoped<TaskbarVisualizerControlViewModel>();
        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        IReadOnlyList<WeakReference> references = CreateScopedVisualizerReferences(provider);
        ForceCollection();

        Assert.All(references, reference => Assert.False(reference.IsAlive));
    }

    private static WeakReference CreateColorPickerReference(IMessenger messenger)
    {
        var viewModel = new ColorPickerControlViewModel(messenger, new ColorPickerControlModel());
        viewModel.Activate();
        viewModel.Deactivate();
        return new WeakReference(viewModel);
    }

    private static IReadOnlyList<WeakReference> CreateScopedVisualizerReferences(
        ServiceProvider provider)
    {
        var references = new List<WeakReference>();
        for (int cycle = 0; cycle < 20; cycle++)
        {
            using IServiceScope scope = provider.CreateScope();
            var viewModel = scope.ServiceProvider.GetRequiredService<TaskbarVisualizerControlViewModel>();
            var model = scope.ServiceProvider.GetRequiredService<TaskbarVisualizerControlModel>();
            Assert.Same(model, viewModel.ControlModel);
            viewModel.Activate();
            viewModel.Deactivate();
            references.Add(new WeakReference(viewModel));
            references.Add(new WeakReference(model));
        }

        return references;
    }

    private static void ForceCollection()
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
    }
}
