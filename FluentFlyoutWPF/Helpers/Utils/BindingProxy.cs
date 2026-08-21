using System.Windows;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Binding Proxy

/// <summary>
/// Makes a view model available to bindings declared in templates, whose name
/// scopes and visual trees do not include the page that owns the template.
/// </summary>
public sealed class BindingProxy : Freezable
{
    #region Data Dependency Property

    public object? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(
            nameof(Data),
            typeof(object),
            typeof(BindingProxy));

    #endregion

    #region Freezable Factory

    protected override Freezable CreateInstanceCore() =>
        new BindingProxy();

    #endregion
}

#endregion
