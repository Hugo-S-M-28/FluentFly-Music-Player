using System;

namespace FluentFlyoutWPF.Contracts;

#region Acrylic Support Service Contract

public interface IAcrylicSupportService
{
    #region Support State & Properties

    bool IsSupported { get; }
    string? FailureMessage { get; }

    #endregion

    #region Support Changed Events

    event EventHandler? SupportChanged;

    #endregion
}

#endregion
