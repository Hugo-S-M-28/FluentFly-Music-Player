using System;
using System.Buffers;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Storage.Streams;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Models;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Contracts;

namespace FluentFlyoutWPF.Services;

#region Result Types & Models

/// <summary>
/// Resultado del procesamiento del color de acento de la carátula.
/// </summary>
public sealed class PlaybackAccentColorResult
{
    /// <summary>
    /// Pincel con el color de acento extraído (puede ser null).
    /// </summary>
    public SolidColorBrush? AccentBrush { get; }

    /// <summary>
    /// Indica si el color proviene de una carátula confiable (no plana ni inválida).
    /// </summary>
    public bool HasReliableAlbumArtAccent { get; }

    /// <summary>
    /// Clave única que identifica la solicitud.
    /// </summary>
    public string AccentKey { get; }

    /// <summary>
    /// Indica si el resultado corresponde a la solicitud actualmente activa.
    /// </summary>
    public bool IsCurrent { get; }

    public PlaybackAccentColorResult(SolidColorBrush? accentBrush, bool hasReliableAlbumArtAccent, string accentKey, bool isCurrent)
    {
        AccentBrush = accentBrush;
        HasReliableAlbumArtAccent = hasReliableAlbumArtAccent;
        AccentKey = accentKey;
        IsCurrent = isCurrent;
    }
}

#endregion

public sealed class PlaybackAccentColorService
{
    #region Accent Extraction State & Color Science Dependencies

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly object _stateLock = new();
    private readonly IMessenger _messenger;
    private readonly IMediaArtworkService _artworkService;
    private readonly IMediaArtworkAnalysisService _analysisService;
    private string _currentRequestKey = string.Empty;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, PlaybackAccentColorResult> _resultCache = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Task<PlaybackAccentColorResult>> _inFlightTasks = new();

    public PlaybackAccentColorService(
        IMessenger messenger,
        IMediaArtworkService artworkService,
        IMediaArtworkAnalysisService analysisService)
    {
        _messenger = messenger;
        _artworkService = artworkService;
        _analysisService = analysisService;
    }

    #endregion

    #region Accent Color Processing Pipeline

    /// <summary>
    /// Procesa de forma asíncrona el color de acento para la reproducción actual.
    /// </summary>
    /// <returns>Resultado con el pincel de acento y metadatos de confiabilidad.</returns>
    public async Task<PlaybackAccentColorResult> ProcessPlaybackAccentColorAsync(
        PlaybackSourceKind sourceKind,
        string sessionId,
        string title,
        string artist,
        IRandomAccessStreamReference? thumbnailRef,
        BitmapImage? internalCover)
    {
        BitmapSource? imageToProcess = null;
        int thumbnailHash = 0;

        // ── Obtener imagen y hash según la fuente ──
        if (sourceKind == PlaybackSourceKind.Internal)
        {
            imageToProcess = internalCover;
            thumbnailHash = _analysisService.GetContentHash(internalCover);
        }
        else if (sourceKind == PlaybackSourceKind.External && thumbnailRef != null)
        {
            var artResult = await _artworkService.LoadThumbnailAsync(
                thumbnailRef,
                MediaArtworkSize.AlbumCard,
                CancellationToken.None).ConfigureAwait(false);
            thumbnailHash = artResult.ContentHash;
            imageToProcess = artResult.Image;
        }

        string requestKey = $"{sourceKind}_{sessionId}_{title}_{artist}_{thumbnailHash}";

        lock (_stateLock)
        {
            _currentRequestKey = requestKey;
        }

        // ── Verificar caché de resultados ──
        if (_resultCache.TryGetValue(requestKey, out var cachedResult))
        {
            AccentColorState.SetAlbumArtAccent(
                cachedResult.AccentBrush,
                cachedResult.HasReliableAlbumArtAccent && cachedResult.AccentBrush is not null);
            return cachedResult;
        }

        // ── Obtener o crear tarea en vuelo ──
        Task<PlaybackAccentColorResult>? processingTask;
        lock (_stateLock)
        {
            if (!_inFlightTasks.TryGetValue(requestKey, out processingTask))
            {
                processingTask = ProcessPlaybackAccentColorInternalAsync(
                    sourceKind,
                    requestKey,
                    thumbnailHash,
                    imageToProcess);
                _inFlightTasks[requestKey] = processingTask;
            }
        }

        try
        {
            return await processingTask.ConfigureAwait(false);
        }
        finally
        {
            _inFlightTasks.TryRemove(requestKey, out _);
        }
    }

    private async Task<PlaybackAccentColorResult> ProcessPlaybackAccentColorInternalAsync(
        PlaybackSourceKind sourceKind,
        string requestKey,
        int thumbnailHash,
        BitmapSource? imageToProcess)
    {
        Logger.Info($"Starting accent color processing for: {requestKey}");

        bool isReliable = imageToProcess != null && _analysisService.IsReliable(imageToProcess);

        // ── Verificación adicional de planitud (evita colores planos) ──
        try
        {
            if (imageToProcess != null && isReliable)
            {
                if (!imageToProcess.IsFrozen && imageToProcess.CanFreeze)
                {
                    try { imageToProcess.Freeze(); } catch { }
                }

                bool isFlat = false;
                try
                {
                    var sourceBitmap = imageToProcess;
                    await Task.Run(() =>
                    {
                        var formattedBitmap = new FormatConvertedBitmap();
                        formattedBitmap.BeginInit();
                        formattedBitmap.Source = sourceBitmap;
                        formattedBitmap.DestinationFormat = PixelFormats.Bgra32;
                        formattedBitmap.EndInit();
                        formattedBitmap.Freeze();

                        int width = formattedBitmap.PixelWidth;
                        int height = formattedBitmap.PixelHeight;
                        int stride = width * 4;
                        byte[] pixels = ArrayPool<byte>.Shared.Rent(height * stride);
                        try
                        {
                            formattedBitmap.CopyPixels(pixels, stride, 0);
                            if (_analysisService.IsNearlyFlat(pixels, width, height))
                            {
                                isFlat = true;
                            }
                        }
                        finally
                        {
                            ArrayPool<byte>.Shared.Return(pixels);
                        }
                    }).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Failed to check flatness for image");
                    isFlat = true;
                }

                if (isFlat)
                {
                    Logger.Warn($"Cover art image rejected because it is nearly flat: {requestKey}");
                    isReliable = false;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Error loading or checking cover art for: {requestKey}");
            isReliable = false;
        }

        // ── Extracción del color dominante ──
        SolidColorBrush? accentBrush = null;

        if (isReliable && imageToProcess != null)
        {
            try
            {
                var colors = await Task.Run(() =>
                {
                    string cacheKey = thumbnailHash.ToString();
                    return _analysisService.GetDominantColors(imageToProcess, 1, cacheKey);
                }).ConfigureAwait(false);

                accentBrush = colors.FirstOrDefault();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, $"Error extracting dominant colors for: {requestKey}");
                accentBrush = null;
            }
        }

        // ── Verificar que la solicitud sigue siendo actual ──
        bool isCurrent = false;
        lock (_stateLock)
        {
            if (_currentRequestKey == requestKey)
            {
                isCurrent = true;
            }
        }

        if (!isCurrent)
        {
            Logger.Info($"Discarded obsolete accent color result for: {requestKey}");
            return new PlaybackAccentColorResult(null, false, requestKey, false);
        }

        AccentColorState.SetAlbumArtAccent(
            accentBrush,
            isReliable && accentBrush is not null);

        // Mantener sincronizados los controles que dependen de los recursos de acento compartidos.
        _messenger.Send(new UpdateAccentColorMessage());

        var result = new PlaybackAccentColorResult(accentBrush, isReliable && accentBrush != null, requestKey, true);

        // Mantener el caché en un tamaño razonable.
        if (_resultCache.Count > 64)
        {
            _resultCache.Clear();
        }
        _resultCache[requestKey] = result;

        return result;
    }

    /// <summary>
    /// Limpia el color de acento actual y notifica a los suscriptores.
    /// </summary>
    public void ClearAccentColor()
    {
        lock (_stateLock)
        {
            _currentRequestKey = string.Empty;
        }

        _resultCache.Clear();
        AccentColorState.Clear();
        _messenger.Send(new UpdateAccentColorMessage());
    }

    #endregion
}

#region Static Album Art Accent State Storage

/// <summary>
/// Almacenamiento estático y thread-safe para el pincel de acento de la carátula.
/// </summary>
public static class AccentColorState
{
    private static readonly object SyncRoot = new();
    private static SolidColorBrush? _albumArtAccentBrush;
    private static bool _hasReliableAlbumArtAccent;

    public static SolidColorBrush? AlbumArtAccentBrush
    {
        get
        {
            lock (SyncRoot)
            {
                return _albumArtAccentBrush;
            }
        }
    }

    public static bool HasReliableAlbumArtAccent
    {
        get
        {
            lock (SyncRoot)
            {
                return _hasReliableAlbumArtAccent;
            }
        }
    }

    public static void SetAlbumArtAccent(
        SolidColorBrush? brush,
        bool isReliable)
    {
        lock (SyncRoot)
        {
            if (!isReliable || brush is null)
            {
                _albumArtAccentBrush = null;
                _hasReliableAlbumArtAccent = false;
                return;
            }

            var frozenBrush = brush.IsFrozen ? brush : brush.CloneCurrentValue();
            if (!frozenBrush.IsFrozen)
            {
                frozenBrush.Freeze();
            }

            _albumArtAccentBrush = frozenBrush;
            _hasReliableAlbumArtAccent = true;
        }
    }

    public static void Clear() => SetAlbumArtAccent(null, false);
}

#endregion
