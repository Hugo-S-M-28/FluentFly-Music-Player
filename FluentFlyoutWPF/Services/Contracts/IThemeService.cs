namespace FluentFlyoutWPF.Services;

#region Theme Service Contract

public interface IThemeService
{
    #region Theme Operations

    void ApplyTheme(int theme);
    void RefreshTaskbarWidget();

    #endregion
}

#endregion
