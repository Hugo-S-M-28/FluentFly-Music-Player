// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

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

public sealed class PlaybackAccentColorResult
{
    public SolidColorBrush? AccentBrush { get; }
    public bool HasReliableAlbumArtAccent { get; }
    public string AccentKey { get; }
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

    public async Task<PlaybackAccentColorResult> ProcessPlaybackAccentColorAsync(
        PlaybackSourceKind sourceKind,
        string sessionId,
        string title,
        string artist,
        IRandomAccessStreamReference? thumbnailRef,
        BitmapImage? internalCover)
    {
        // Compute stable thumbnail hash
        int thumbnailHash = 0;
        if (sourceKind == PlaybackSourceKind.Internal)
        {
            thumbnailHash = _analysisService.GetContentHash(internalCover);
        }
        else if (sourceKind == PlaybackSourceKind.External && thumbnailRef != null)
        {
            thumbnailHash = (await _artworkService.LoadThumbnailAsync(
                thumbnailRef,
                MediaArtworkSize.AlbumCard,
                CancellationToken.None).ConfigureAwait(false)).ContentHash;
        }

        string requestKey = $"{sourceKind}_{sessionId}_{title}_{artist}_{thumbnailHash}";

        lock (_stateLock)
        {
            _currentRequestKey = requestKey;
        }

        Logger.Info($"Starting accent color processing for: {requestKey}");

        BitmapSource? imageToProcess = null;
        bool isReliable = false;

        try
        {
            if (sourceKind == PlaybackSourceKind.Internal)
            {
                imageToProcess = internalCover;
                isReliable = imageToProcess != null && _analysisService.IsReliable(imageToProcess);
            }
            else // External
            {
                if (thumbnailRef != null)
                {
                    var thumbImage = (await _artworkService.LoadThumbnailAsync(
                        thumbnailRef,
                        MediaArtworkSize.AlbumCard,
                        CancellationToken.None).ConfigureAwait(false)).Image;
                    if (thumbImage != null)
                    {
                        imageToProcess = thumbImage;
                        isReliable = _analysisService.IsReliable(thumbImage);
                    }
                }
            }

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

        // Verify request is still active/current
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

        // Keep controls that rely on the shared accent resources (rather than a
        // page-local binding) synchronized with the current playback artwork.
        _messenger.Send(new UpdateAccentColorMessage());

        return new PlaybackAccentColorResult(accentBrush, isReliable && accentBrush != null, requestKey, true);
    }

    public void ClearAccentColor()
    {
        lock (_stateLock)
        {
            _currentRequestKey = string.Empty;
        }

        AccentColorState.Clear();
        _messenger.Send(new UpdateAccentColorMessage());
    }

    #endregion
}

#region Static Album Art Accent State Storage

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

