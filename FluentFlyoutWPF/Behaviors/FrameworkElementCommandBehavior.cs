using System.Windows;
using System.Windows.Input;

namespace FluentFlyoutWPF.Behaviors;

public static class FrameworkElementCommandBehavior
{
    #region Attached Dependency Properties & Accessors

    public static readonly DependencyProperty LoadedCommandProperty =
        DependencyProperty.RegisterAttached(
            "LoadedCommand",
            typeof(ICommand),
            typeof(FrameworkElementCommandBehavior),
            new PropertyMetadata(null, OnLoadedCommandChanged));

    public static readonly DependencyProperty UnloadedCommandProperty =
        DependencyProperty.RegisterAttached(
            "UnloadedCommand",
            typeof(ICommand),
            typeof(FrameworkElementCommandBehavior),
            new PropertyMetadata(null, OnUnloadedCommandChanged));

    public static readonly DependencyProperty ActualWidthChangedCommandProperty =
        DependencyProperty.RegisterAttached(
            "ActualWidthChangedCommand",
            typeof(ICommand),
            typeof(FrameworkElementCommandBehavior),
            new PropertyMetadata(null, OnActualWidthChangedCommandChanged));

    public static readonly DependencyProperty CommandParameterProperty =
        DependencyProperty.RegisterAttached(
            "CommandParameter",
            typeof(object),
            typeof(FrameworkElementCommandBehavior),
            new PropertyMetadata(null));

    public static ICommand? GetLoadedCommand(DependencyObject obj) => (ICommand?)obj.GetValue(LoadedCommandProperty);
    public static void SetLoadedCommand(DependencyObject obj, ICommand? value) => obj.SetValue(LoadedCommandProperty, value);
    public static ICommand? GetUnloadedCommand(DependencyObject obj) => (ICommand?)obj.GetValue(UnloadedCommandProperty);
    public static void SetUnloadedCommand(DependencyObject obj, ICommand? value) => obj.SetValue(UnloadedCommandProperty, value);
    public static ICommand? GetActualWidthChangedCommand(DependencyObject obj) => (ICommand?)obj.GetValue(ActualWidthChangedCommandProperty);
    public static void SetActualWidthChangedCommand(DependencyObject obj, ICommand? value) => obj.SetValue(ActualWidthChangedCommandProperty, value);
    public static object? GetCommandParameter(DependencyObject obj) => obj.GetValue(CommandParameterProperty);
    public static void SetCommandParameter(DependencyObject obj, object? value) => obj.SetValue(CommandParameterProperty, value);

    #endregion

    #region FrameworkElement Lifecycle & Routed Event Attachment

    private static void OnLoadedCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement element)
        {
            element.Loaded -= OnLoaded;
            if (e.NewValue is ICommand)
            {
                element.Loaded += OnLoaded;
            }
        }
    }

    private static void OnUnloadedCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement element)
        {
            element.Unloaded -= OnUnloaded;
            if (e.NewValue is ICommand)
            {
                element.Unloaded += OnUnloaded;
            }
        }
    }

    private static void OnActualWidthChangedCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement element)
        {
            element.Loaded -= OnActualWidthChanged;
            element.SizeChanged -= OnActualWidthChanged;
            if (e.NewValue is ICommand)
            {
                element.Loaded += OnActualWidthChanged;
                element.SizeChanged += OnActualWidthChanged;
            }
        }
    }

    #endregion

    #region Routed Event Command Dispatching & Execution Engine

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        ExecuteCommand(sender as DependencyObject, GetLoadedCommand);
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ExecuteCommand(sender as DependencyObject, GetUnloadedCommand);
    }

    private static void OnActualWidthChanged(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            ExecuteCommand(element, GetActualWidthChangedCommand, element.ActualWidth);
        }
    }

    private static void OnActualWidthChanged(object sender, SizeChangedEventArgs e)
    {
        ExecuteCommand(sender as DependencyObject, GetActualWidthChangedCommand, e.NewSize.Width);
    }

    private static void ExecuteCommand(DependencyObject? target, Func<DependencyObject, ICommand?> resolver)
    {
        if (target != null)
        {
            ExecuteCommand(target, resolver, GetCommandParameter(target));
        }
    }

    private static void ExecuteCommand(
        DependencyObject? target,
        Func<DependencyObject, ICommand?> resolver,
        object? parameter)
    {
        if (target == null)
        {
            return;
        }

        var command = resolver(target);
        if (command?.CanExecute(parameter) == true)
        {
            command.Execute(parameter);
        }
    }

    #endregion
}
