using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Classes;

/// <summary>
/// Converts a file path to a BitmapImage for display.
/// Features:
///   - Thread-safe in-memory cache to avoid reloading the same image
///   - Configurable decode size via ConverterParameter (default: 80px for thumbnails)
///   - All images are Frozen for safe cross-thread access
/// </summary>
public class PathToImageConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string path || !File.Exists(path))
            return null;

        // Determine decode pixel width from ConverterParameter (default 80 for small thumbnails)
        int decodeWidth = 80;
        if (parameter is string paramStr && int.TryParse(paramStr, out int pw) && pw > 0)
        {
            decodeWidth = pw;
        }
        else if (parameter is int pi && pi > 0)
        {
            decodeWidth = pi;
        }

        return ArtworkCache.Shared.GetFromFile(path, decodeWidth);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }

    public static void InvalidatePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        ArtworkCache.Shared.Invalidate(path);
    }
}
