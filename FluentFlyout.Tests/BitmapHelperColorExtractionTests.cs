using FluentFlyoutWPF.Helpers.Utils;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace FluentFlyout.Tests;

public class BitmapHelperColorExtractionTests
{
    [Fact]
    public void ExtractRepresentativeColorForTests_PrefersSaturatedAccentOverLargeGrayArea()
    {
        var color = BitmapHelper.ExtractRepresentativeColorForTests(
            (240, 240, 240, 0.9),
            (235, 235, 235, 0.9),
            (220, 40, 70, 1.8),
            (210, 45, 78, 1.8),
            (205, 50, 82, 1.6));

        Assert.True(color.R > color.G);
        Assert.True(color.R > color.B);
        Assert.True(color.G < 120);
    }

    [Fact]
    public void ExtractRepresentativeColorForTests_IgnoresNeutralWhenVividBlueExists()
    {
        var color = BitmapHelper.ExtractRepresentativeColorForTests(
            (70, 70, 70, 1.2),
            (80, 80, 80, 1.2),
            (40, 120, 220, 1.7),
            (45, 125, 225, 1.7));

        Assert.True(color.B > color.R);
        Assert.True(color.B > color.G);
    }

    [Fact]
    public void GetDominantColors_PreservesBlueChannelWithoutSwappingWithGreen()
    {
        int width = 64;
        int height = 64;
        int stride = width * 4;
        byte[] pixels = new byte[height * stride];

        // Fill with deep blue (BGRA: B=220, G=60, R=20, A=255)
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 220;     // B
            pixels[i + 1] = 60;  // G
            pixels[i + 2] = 20;  // R
            pixels[i + 3] = 255; // A
        }

        var bitmap = BitmapSource.Create(
            width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        bitmap.Freeze();

        var colors = BitmapHelper.GetDominantColors(bitmap, 1, "test_blue_art_" + Guid.NewGuid());
        Assert.NotEmpty(colors);

        var accentColor = colors[0].Color;
        Assert.True(accentColor.B > accentColor.G, $"Expected Blue > Green, but got R={accentColor.R}, G={accentColor.G}, B={accentColor.B}");
        Assert.True(accentColor.B > accentColor.R, $"Expected Blue > Red, but got R={accentColor.R}, G={accentColor.G}, B={accentColor.B}");
    }

    [Fact]
    public void GetDominantColors_PreservesGreenChannelWithoutSwappingWithBlue()
    {
        int width = 64;
        int height = 64;
        int stride = width * 4;
        byte[] pixels = new byte[height * stride];

        // Fill with vibrant green (BGRA: B=20, G=220, R=20, A=255)
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 20;      // B
            pixels[i + 1] = 220; // G
            pixels[i + 2] = 20;  // R
            pixels[i + 3] = 255; // A
        }

        var bitmap = BitmapSource.Create(
            width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        bitmap.Freeze();

        var colors = BitmapHelper.GetDominantColors(bitmap, 1, "test_green_art_" + Guid.NewGuid());
        Assert.NotEmpty(colors);

        var accentColor = colors[0].Color;
        Assert.True(accentColor.G > accentColor.B, $"Expected Green > Blue, but got R={accentColor.R}, G={accentColor.G}, B={accentColor.B}");
        Assert.True(accentColor.G > accentColor.R, $"Expected Green > Red, but got R={accentColor.R}, G={accentColor.G}, B={accentColor.B}");
    }
}
