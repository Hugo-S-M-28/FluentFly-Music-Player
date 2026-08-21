using CommunityToolkit.Mvvm.Messaging.Messages;

namespace FluentFlyoutWPF.Models.Messages;

#region Flyout Visibility Messages

public class ShowMediaFlyoutMessage
{
    public bool ToggleMode { get; }
    public bool ForceShow { get; }

    public ShowMediaFlyoutMessage(
        bool toggleMode = false,
        bool forceShow = false)
    {
        ToggleMode = toggleMode;
        ForceShow = forceShow;
    }
}

#endregion

#region Taskbar & System Tray Messages

public class RecreateTaskbarWindowMessage { }

public class RecreateTrayIconMessage { }

public class UpdateTaskbarMessage { }

public class TrayIconStateMessage
{
    public bool Register { get; }

    public TrayIconStateMessage(
        bool register) =>
        Register = register;
}

#endregion

#region Theme & Application Lifecycle Messages

public class ApplyTaskbarWidgetThemeMessage { }

public class UpdateAccentColorMessage { }

public class RequestApplicationShutdownMessage { }

public class ThemeChangedMessage { }

#endregion
