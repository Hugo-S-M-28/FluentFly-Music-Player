using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.ViewModels;
using Xunit;

namespace FluentFlyout.Tests;

[Collection("AccentColorResolver")]
public class PlaybackAccentColorServiceTests
{
    private void RunInStaThread(Action action)
    {
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                throw new Exception("Error on STA thread", ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    private static BitmapImage CreateTestBitmapImage(Color startColor, Color endColor)
    {
        const int width = 96;
        const int height = 96;
        byte[] pixels = new byte[width * height * 4];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                double t = x / (double)(width - 1);
                byte r = (byte)(startColor.R + ((endColor.R - startColor.R) * t));
                byte g = (byte)(startColor.G + ((endColor.G - startColor.G) * t));
                byte b = (byte)(startColor.B + ((endColor.B - startColor.B) * t));
                int offset = ((y * width) + x) * 4;
                pixels[offset] = b;
                pixels[offset + 1] = g;
                pixels[offset + 2] = r;
                pixels[offset + 3] = 255;
            }
        }

        var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new System.Windows.Int32Rect(0, 0, width, height), pixels, width * 4, 0);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = new MemoryStream();
        encoder.Save(stream);
        stream.Position = 0;

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    [Fact]
    public void ResolveReadableAccentBrush_DarkTheme_EnforcesLegibilityForVeryDarkColor()
    {
        RunInStaThread(() =>
        {
            var darkColor = (Color)ColorConverter.ConvertFromString("#120509");
            var brush = new SolidColorBrush(darkColor);
            brush.Freeze();

            try
            {
                var accentSettings = new UserSettings
                {
                    UseAlbumArtAsAccentColor = true,
                    UseCustomAccentColor = false
                };

                // Inject active album art brush
                AccentColorState.SetAlbumArtAccent(brush, isReliable: true);

                // Act - dark theme
                var resolved = AccentColorResolver.ResolveReadableAccentBrush(accentSettings, brush, isDarkTheme: true);

                // El tono se aclara para el tema oscuro sin convertirse en blanco.
                Assert.NotEqual(Colors.White, resolved.Color);
                Assert.True(resolved.Color.R > resolved.Color.B);
                Assert.True(resolved.Color.B > resolved.Color.G);
            }
            finally
            {
                AccentColorState.Clear();
            }
        });
    }

    [Fact]
    public void ResolveReadableAccentBrush_LightTheme_EnforcesLegibilityForVeryLightColor()
    {
        RunInStaThread(() =>
        {
            var lightColor = (Color)ColorConverter.ConvertFromString("#D97732");
            var brush = new SolidColorBrush(lightColor);
            brush.Freeze();

            try
            {
                var accentSettings = new UserSettings
                {
                    UseAlbumArtAsAccentColor = true,
                    UseCustomAccentColor = false
                };

                AccentColorState.SetAlbumArtAccent(brush, isReliable: true);

                // Act - light theme
                var resolved = AccentColorResolver.ResolveReadableAccentBrush(accentSettings, brush, isDarkTheme: false);

                // El tono se oscurece para el tema claro sin convertirse en negro.
                Assert.NotEqual(Color.FromRgb(18, 18, 18), resolved.Color);
                Assert.True(resolved.Color.R > resolved.Color.G);
                Assert.True(resolved.Color.G > resolved.Color.B);
            }
            finally
            {
                AccentColorState.Clear();
            }
        });
    }

    [Fact]
    public async Task ProcessPlaybackAccentColorAsync_CancelsObsoleteRequest()
    {
        var service = CreateService();
        BitmapImage obsoleteImage = null!;
        BitmapImage currentImage = null!;

        RunInStaThread(() =>
        {
            obsoleteImage = CreateTestBitmapImage(Colors.Red, Colors.Goldenrod);
            currentImage = CreateTestBitmapImage(Colors.DeepSkyBlue, Colors.MediumPurple);
        });

        // Start request 1 (obsolete)
        var task1 = service.ProcessPlaybackAccentColorAsync(
            PlaybackSourceKind.Internal,
            "InternalPlayer",
            "ObsoleteTitle",
            "Artist1",
            null,
            obsoleteImage);

        // Immediately start request 2 (current)
        var task2 = service.ProcessPlaybackAccentColorAsync(
            PlaybackSourceKind.Internal,
            "InternalPlayer",
            "CurrentTitle",
            "Artist1",
            null,
            currentImage);

        var result1 = await task1;
        var result2 = await task2;

        // Assert: Result 1 is discarded/obsolete
        Assert.False(result1.IsCurrent);
        Assert.False(result1.HasReliableAlbumArtAccent);
        Assert.Null(result1.AccentBrush);

        // Result 2 belongs to the latest request and may safely drive the UI.
        Assert.True(result2.IsCurrent);
        Assert.True(result2.HasReliableAlbumArtAccent);
        Assert.NotNull(result2.AccentBrush);
    }

    [Fact]
    public async Task ProcessPlaybackAccentColorAsync_NullExternalThumbnailClearsOldAlbumArtAccent()
    {
        var service = CreateService();
        var staleBrush = new SolidColorBrush(Colors.Magenta);
        staleBrush.Freeze();
        AccentColorState.SetAlbumArtAccent(staleBrush, isReliable: true);

        var result = await service.ProcessPlaybackAccentColorAsync(
            PlaybackSourceKind.External,
            "ExternalSession",
            "Track Without Art",
            "Artist",
            null,
            null);

        Assert.True(result.IsCurrent);
        Assert.False(result.HasReliableAlbumArtAccent);
        Assert.Null(result.AccentBrush);
        Assert.False(AccentColorState.HasReliableAlbumArtAccent);
        Assert.Null(AccentColorState.AlbumArtAccentBrush);
    }

    [Fact]
    public async Task ProcessPlaybackAccentColorAsync_FlatCoverRejectsAlbumArtAccent()
    {
        var service = CreateService();
        BitmapImage flatCover = null!;

        RunInStaThread(() =>
        {
            flatCover = CreateTestBitmapImage(Colors.DarkSlateGray, Colors.DarkSlateGray);
        });

        var staleBrush = new SolidColorBrush(Colors.Magenta);
        staleBrush.Freeze();
        AccentColorState.SetAlbumArtAccent(staleBrush, isReliable: true);

        try
        {
            var result = await service.ProcessPlaybackAccentColorAsync(
                PlaybackSourceKind.Internal,
                "InternalPlayer",
                "Flat Cover",
                "Artist",
                null,
                flatCover);

            Assert.True(result.IsCurrent);
            Assert.False(result.HasReliableAlbumArtAccent);
            Assert.Null(result.AccentBrush);
            Assert.False(AccentColorState.HasReliableAlbumArtAccent);
            Assert.Null(AccentColorState.AlbumArtAccentBrush);
        }
        finally
        {
            AccentColorState.Clear();
        }
    }

    [Fact]
    public void ArtworkAnalysis_IdentifiesSmallAndNullImages()
    {
        var analysis = new MediaArtworkService();
        RunInStaThread(() =>
        {
            // Create a small 10x10 bitmap image
            var smallBmp = new WriteableBitmap(10, 10, 96, 96, PixelFormats.Bgra32, null);
            Assert.False(analysis.IsReliable(smallBmp));

            // Create a normal 100x100 bitmap image
            var normalBmp = new WriteableBitmap(100, 100, 96, 96, PixelFormats.Bgra32, null);
            Assert.True(analysis.IsReliable(normalBmp));
        });
    }

    [Fact]
    public void ArtworkAnalysis_IdentifiesFlatImages()
    {
        var analysis = new MediaArtworkService();
        int width = 8;
        int height = 8;
        byte[] flatPixels = new byte[width * height * 4];
        for (int i = 0; i < flatPixels.Length; i += 4)
        {
            flatPixels[i] = 100;     // B
            flatPixels[i + 1] = 100; // G
            flatPixels[i + 2] = 100; // R
            flatPixels[i + 3] = 255; // A
        }

        Assert.True(analysis.IsNearlyFlat(flatPixels, width, height));

        // Create non-flat pixels (one pixel is significantly different)
        byte[] variedPixels = new byte[width * height * 4];
        Array.Copy(flatPixels, variedPixels, flatPixels.Length);
        variedPixels[0] = 250; // blue channel varied
        variedPixels[1] = 0;   // green channel varied
        variedPixels[2] = 0;   // red channel varied

        Assert.False(analysis.IsNearlyFlat(variedPixels, width, height));
    }

    private static PlaybackAccentColorService CreateService() => new(
        new WeakReferenceMessenger(),
        new MediaArtworkService(),
        new MediaArtworkService());
}
