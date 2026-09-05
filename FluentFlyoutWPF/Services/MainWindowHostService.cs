using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using MicaWPF.Core.Extensions;

namespace FluentFlyoutWPF.Services;

#region Main Window Host Implementation

/// <summary>
/// Implementación de <see cref="IMainWindowHost"/> que envuelve la ventana principal,
/// gestiona la animación de tamaño, la aplicación de acento y los eventos de la ventana.
/// </summary>
public sealed class MainWindowHost : IMainWindowHost
{
    #region Dependencias y ciclo de vida

    private readonly MainWindow _window;
    private readonly MainWindowAccentColorApplier _accentColorApplier;
    private readonly IFlyoutAnimationService _animationService;
    private readonly SystemHookService _systemHookService;
    private readonly RoutedEventHandler _loadedHandler;
    private readonly MouseEventHandler _pointerEnteredHandler;
    private readonly EventHandler _closedHandler;
    private System.Windows.Threading.DispatcherTimer? _suspendTimer;
    private bool _disposed;

    public MainWindowHost(
        MainWindow window,
        UserSettings settings,
        Action notifyAccentChanged,
        IFlyoutAnimationService animationService,
        SystemHookService systemHookService)
        : this(window, settings, notifyAccentChanged, null, animationService, systemHookService)
    {
    }

    public MainWindowHost(
        MainWindow window,
        UserSettings settings,
        Action notifyAccentChanged,
        Action? updateNowPlayingForegrounds,
        IFlyoutAnimationService animationService,
        SystemHookService systemHookService)
    {
        _window = window;
        _animationService = animationService;
        _systemHookService = systemHookService;
        _accentColorApplier = new MainWindowAccentColorApplier(
            window,
            settings,
            notifyAccentChanged,
            updateNowPlayingForegrounds);

        // Crear manejadores para poder desuscribirlos en Dispose.
        _loadedHandler = (_, _) => Loaded?.Invoke(this, EventArgs.Empty);
        _pointerEnteredHandler = (_, _) => PointerEntered?.Invoke(this, EventArgs.Empty);
        _closedHandler = (_, _) => Closed?.Invoke(this, EventArgs.Empty);

        _window.Loaded += _loadedHandler;
        _window.MouseEnter += _pointerEnteredHandler;
        _window.Closed += _closedHandler;
    }

    #endregion

    #region Eventos y estado de la ventana

    public event EventHandler? Loaded;
    public event EventHandler? PointerEntered;
    public event EventHandler? Closed;

    /// <summary>
    /// Indica si la ventana está actualmente visible.
    /// </summary>
    public bool IsVisible => _window.IsVisible;

    /// <summary>
    /// Indica si el puntero está sobre la ventana.
    /// </summary>
    public bool IsPointerOver => _window.IsMouseOver;

    /// <summary>
    /// Obtiene el identificador nativo de la ventana.
    /// </summary>
    public nint Handle => new WindowInteropHelper(_window).Handle;

    #endregion

    #region Operaciones de visibilidad y topmost

    /// <summary>
    /// Oculta la ventana.
    /// </summary>
    public void Hide() => _window.Hide();

    /// <summary>
    /// Hace visible la ventana.
    /// </summary>
    public void SetVisible() => _window.Visibility = Visibility.Visible;

    /// <summary>
    /// Habilita el efecto de fondo (backdrop) de la ventana.
    /// </summary>
    public void EnableBackdrop() => _window.EnableBackdrop();

    /// <summary>
    /// Asegura que la ventana esté en el nivel superior (topmost).
    /// </summary>
    public void EnsureTopmost() => WindowHelper.SetTopmost(_window);

    #endregion

    #region Animación de apertura/cierre

    /// <summary>
    /// Abre la ventana con animación, suspendiendo temporalmente el comportamiento
    /// de animación de altura para evitar conflictos.
    /// </summary>
    public void OpenAnimated() =>
        SuspendSizeAnimation(_animationService.GetDuration(), () => _animationService.Open(_window));

    /// <summary>
    /// Cierra la ventana con animación, suspendiendo temporalmente el comportamiento
    /// de animación de altura.
    /// </summary>
    public void CloseAnimated() =>
        SuspendSizeAnimation(_animationService.GetDuration(), () => _animationService.Close(_window));

    /// <summary>
    /// Desactiva temporalmente <see cref="AnimatedWindowHeightBehavior"/> durante
    /// la duración especificada para que la animación de apertura/cierre no compita
    /// con la animación de tamaño.
    /// </summary>
    /// <param name="durationMs">Duración de la suspensión en milisegundos.</param>
    /// <param name="action">Acción de animación a ejecutar.</param>
    private void SuspendSizeAnimation(int durationMs, Action action)
    {
        AnimatedWindowHeightBehavior.SetIsSuspended(_window, true);
        try
        {
            action();
        }
        finally
        {
            if (_suspendTimer == null)
            {
                _suspendTimer = new System.Windows.Threading.DispatcherTimer();
                _suspendTimer.Tick += (_, _) =>
                {
                    _suspendTimer.Stop();
                    AnimatedWindowHeightBehavior.SetIsSuspended(_window, false);
                };
            }
            else
            {
                _suspendTimer.Stop();
            }

            _suspendTimer.Interval = TimeSpan.FromMilliseconds(durationMs);
            _suspendTimer.Start();
        }
    }

    #endregion

    #region Aplicación de acento y hooks del sistema

    /// <summary>
    /// Aplica el color de acento a la ventana.
    /// </summary>
    /// <param name="brush">Pincel del color de acento.</param>
    /// <param name="notifyOthers">Indica si se notifica a otros suscriptores.</param>
    public void ApplyAccentColor(SolidColorBrush? brush, bool notifyOthers) =>
        _accentColorApplier.ApplyAccentColor(brush, notifyOthers);

    /// <summary>
    /// Inicializa los hooks del sistema asociados a la ventana.
    /// </summary>
    public void InitializePlatformHooks() => _systemHookService.Initialize(_window);

    #endregion

    #region Ejecución en el dispatcher

    /// <summary>
    /// Ejecuta una acción de forma síncrona en el hilo de la interfaz de usuario.
    /// </summary>
    public void Invoke(Action action) => _window.Dispatcher.Invoke(action);

    /// <summary>
    /// Ejecuta una acción de forma asíncrona en el hilo de la interfaz de usuario.
    /// </summary>
    public void InvokeAsync(Action action) => _ = _window.Dispatcher.InvokeAsync(action);

    /// <summary>
    /// Ejecuta una función asíncrona en el hilo de la interfaz de usuario.
    /// </summary>
    public void InvokeAsync(Func<Task> action) => _ = _window.Dispatcher.InvokeAsync(action);

    #endregion

    #region Liberación de recursos

    /// <summary>
    /// Libera los recursos y desuscribe los manejadores de eventos.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _suspendTimer?.Stop();
        _window.Loaded -= _loadedHandler;
        _window.MouseEnter -= _pointerEnteredHandler;
        _window.Closed -= _closedHandler;
    }

    #endregion
}

#endregion
