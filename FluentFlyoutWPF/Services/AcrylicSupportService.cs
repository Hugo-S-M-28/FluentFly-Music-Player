using FluentFlyout.Classes;
using FluentFlyoutWPF.Contracts;

namespace FluentFlyoutWPF.Services;

public sealed class AcrylicSupportService : IAcrylicSupportService
{
    public bool IsSupported => WindowBlurHelper.IsAcrylicSupported;
    public string? FailureMessage => WindowBlurHelper.LastAcrylicFailureMessage;

    public event EventHandler? SupportChanged
    {
        add => WindowBlurHelper.AcrylicSupportChanged += value;
        remove => WindowBlurHelper.AcrylicSupportChanged -= value;
    }
}
