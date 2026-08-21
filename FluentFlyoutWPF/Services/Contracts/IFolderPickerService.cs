namespace FluentFlyoutWPF.Contracts;

#region Folder Picker Service Contract

public interface IFolderPickerService
{
    #region Folder Picker Operations

    string? PickFolder(
        string description);

    #endregion
}

#endregion
