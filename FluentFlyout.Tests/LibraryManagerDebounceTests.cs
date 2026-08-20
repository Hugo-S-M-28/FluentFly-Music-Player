using FluentFlyoutWPF.Helpers;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class LibraryManagerDebounceTests
{
    [Fact]
    public async Task WaitForDebounce_CancellationCompletesWithoutAnException()
    {
        using var cancellation = new CancellationTokenSource();
        Task<bool> wait = LibraryService.WaitForDebounceAsync(
            TimeSpan.FromSeconds(10),
            cancellation.Token);

        cancellation.Cancel();

        Assert.False(await wait);
        Assert.True(wait.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task WaitForDebounce_ElapsedDelayAllowsTheLatestBatchToRun()
    {
        Assert.True(await LibraryService.WaitForDebounceAsync(
            TimeSpan.Zero,
            CancellationToken.None));
    }
}
