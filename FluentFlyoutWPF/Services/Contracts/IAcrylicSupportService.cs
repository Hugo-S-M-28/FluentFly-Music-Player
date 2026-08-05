namespace FluentFlyoutWPF.Contracts;

public interface IAcrylicSupportService
{
    bool IsSupported { get; }
    string? FailureMessage { get; }
    event EventHandler? SupportChanged;
}
