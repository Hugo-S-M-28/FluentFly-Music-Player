using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using MicaWPF.Core.Extensions;
using Windows.Media.Control;

namespace FluentFlyoutWPF.Services.Coordinators;

/// <summary>
/// Coordina la lógica de mostrar/ocultar el flyout de medios, incluyendo
/// el debounce, la validación de condiciones, el ciclo de auto-cierre
/// y la comunicación con la ventana principal.
/// </summary>
public sealed class MediaFlyoutCoordinator : IDisposable
{
    #region Dependencias y Estado Interno

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly IPlaybackService _playbackService;
    private readonly ISettingsService _settingsService;
    private readonly NextUpCoordinator _nextUpCoordinator;
    private readonly TimeProvider _timeProvider;
    private readonly IFlyoutAnimationService _animationService;

    private CancellationTokenSource? _lifetimeCts;
    private IMainWindowHost? _host;
    private MainWindowViewModel? _viewModel;
    private Func<Task>? _refreshMediaState;
    private Action<GlobalSystemMediaTransportControlsSessionPlaybackStatus?>? _setPlaybackState;

    private long _lastShowTimestamp;
    private bool _isHiding = true;

    public MediaFlyoutCoordinator(
        IPlaybackSourceResolver playbackSourceResolver,
        IPlaybackService playbackService,
        ISettingsService settingsService,
        NextUpCoordinator nextUpCoordinator,
        TimeProvider timeProvider,
        IFlyoutAnimationService animationService)
    {
        _playbackSourceResolver = playbackSourceResolver;
        _playbackService = playbackService;
        _settingsService = settingsService;
        _nextUpCoordinator = nextUpCoordinator;
        _timeProvider = timeProvider;
        _animationService = animationService;
    }

    #endregion

    #region Vinculación con la Ventana Principal

    /// <summary>
    /// Conecta el coordinador con los elementos de la interfaz de usuario necesarios.
    /// </summary>
    public void Attach(
        IMainWindowHost host,
        MainWindowViewModel viewModel,
        Func<Task> refreshMediaState,
        Action<GlobalSystemMediaTransportControlsSessionPlaybackStatus?> setPlaybackState)
    {
        _host = host;
        _viewModel = viewModel;
        _refreshMediaState = refreshMediaState;
        _setPlaybackState = setPlaybackState;
    }

    #endregion

    #region Mostrar y Alternar el Flyout

    /// <summary>
    /// Intenta mostrar el flyout aplicando un debounce de 200 ms.
    /// </summary>
    public bool TryShowDebounced()
    {
        long current = _timeProvider.GetTimestamp();
        if (_lastShowTimestamp != 0 &&
            _timeProvider.GetElapsedTime(_lastShowTimestamp, current) < TimeSpan.FromMilliseconds(200))
        {
            return false;
        }

        _lastShowTimestamp = current;
        _ = ShowAsync();
        return true;
    }

    /// <summary>
    /// Muestra el flyout de medios. Si ya está visible y <paramref name="toggleMode"/> es true, lo oculta.
    /// </summary>
    public async Task ShowAsync(bool toggleMode = false, bool forceShow = false)
    {
        if (_host is null || _viewModel is null || _refreshMediaState is null)
            return;

        // ── Alternar: si está visible y se pide ocultar ──
        if (toggleMode && _host.IsVisible && !_isHiding)
        {
            await HideFlyoutAsync();
            return;
        }

        // ── Resolver fuente de reproducción y validar condiciones ──
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.None)
            return;

        if (!forceShow && !_settingsService.Current.MediaFlyoutEnabled)
        {
            Logger.Debug("Media flyout suprimido porque está deshabilitado.");
            return;
        }

        if (FullscreenDetector.IsFullscreenApplicationRunning(_settingsService.Current.DisableIfFullscreen))
        {
            Logger.Debug("Media flyout suprimido porque hay una aplicación en pantalla completa.");
            return;
        }

        // ── Actualizar estado de medios y reflejar en la barra de progreso ──
        await _refreshMediaState();
        if (_settingsService.Current.SeekbarEnabled)
        {
            var status = resolved.Kind == PlaybackSourceKind.External
                ? resolved.ExternalSession?.ControlSession.SafeGetPlaybackInfo()?.PlaybackStatus
                : _playbackService.IsPlaying
                    ? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                    : GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused;
            _setPlaybackState?.Invoke(status);
        }

        // ── Cerrar el flyout de "siguiente" si está abierto ──
        _nextUpCoordinator.CloseIfOpen(ignoreSafeguard: true);

        // ── Mostrar o animar la apertura ──
        bool needsAnimation = !_host.IsVisible || _isHiding;
        _host.SetVisible();
        if (needsAnimation)
        {
            _isHiding = false;
            _host.OpenAnimated();
        }

        // ── Configurar temporizador de cierre automático ──
        CancelLifetime();
        _lifetimeCts = new CancellationTokenSource();
        _host.EnsureTopmost();
        _host.EnableBackdrop();
        _ = RunAutoCloseLoopAsync(_lifetimeCts.Token);
    }

    #endregion

    #region Ocultar Flyout

    /// <summary>
    /// Oculta el flyout con animación y actualiza el estado de reproducción si corresponde.
    /// </summary>
    private async Task HideFlyoutAsync()
    {
        if (_host is null)
            return;

        _isHiding = true;
        CancelLifetime(); // Detiene el bucle de auto-cierre si está activo.
        _host.CloseAnimated();
        await Task.Delay(TimeSpan.FromMilliseconds(_animationService.GetDuration()), _timeProvider);

        // Si durante la animación se volvió a mostrar, no ocultar.
        if (!_isHiding)
            return;

        _host.Hide();
        if (_settingsService.Current.SeekbarEnabled)
        {
            _setPlaybackState?.Invoke(GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused);
        }
        _isHiding = false;
    }

    #endregion

    #region Bucle de Auto-Cierre y Esperas

    /// <summary>
    /// Bucle que cierra automáticamente el flyout después de un tiempo sin interacción.
    /// </summary>
    private async Task RunAutoCloseLoopAsync(CancellationToken token)
    {
        if (_host is null)
            return;

        while (!token.IsCancellationRequested)
        {
            // Pequeña espera para comprobar el estado periódicamente.
            if (!await WaitForDelayAsync(TimeSpan.FromMilliseconds(100), token))
                return;

            // Si el puntero está encima o se debe mantener siempre visible, no cerrar.
            if (_host.IsPointerOver || _settingsService.Current.MediaFlyoutAlwaysDisplay)
                continue;

            // Esperar el tiempo configurado antes de cerrar.
            if (!await WaitForDelayAsync(TimeSpan.FromMilliseconds(_settingsService.Current.Duration), token))
                return;

            if (_host.IsPointerOver)
                continue;

            // Iniciar secuencia de ocultación.
            await HideFlyoutAsync();
            return;
        }
    }

    /// <summary>
    /// Espera de forma cancelable usando <see cref="TimeProvider"/>.
    /// </summary>
    private async Task<bool> WaitForDelayAsync(TimeSpan delay, CancellationToken token)
    {
        if (token.IsCancellationRequested)
            return false;

        var cancellationCompletion = new TaskCompletionSource<object?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = token.Register(
            static state => ((TaskCompletionSource<object?>)state!).TrySetResult(null),
            cancellationCompletion);

        Task delayTask = Task.Delay(delay, _timeProvider);
        Task completedTask = await Task.WhenAny(delayTask, cancellationCompletion.Task);
        return ReferenceEquals(completedTask, delayTask) && !token.IsCancellationRequested;
    }

    #endregion

    #region Gestión del Ciclo de Vida y Liberación

    private void CancelLifetime()
    {
        _lifetimeCts?.Cancel();
        _lifetimeCts?.Dispose();
        _lifetimeCts = null;
    }

    public void Dispose()
    {
        CancelLifetime();
        _host = null;
        _viewModel = null;
        _refreshMediaState = null;
        _setPlaybackState = null;
    }

    #endregion
}
