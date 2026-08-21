namespace FluentFlyoutWPF.Contracts;

#region File Dialog Service Contract

public interface IFileDialogService
{
    #region Dialog Operations

    string? OpenFile(
        string title,
        string filter);

    string? SaveFile(
        string title,
        string filter,
        string defaultFileName = "");

    #endregion
}

#endregion
