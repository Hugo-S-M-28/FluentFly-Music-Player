using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Helpers.Converters;

/// <summary>
/// Visual-only converter used by queue item templates to mark the current
/// track without putting presentation helpers in a control code-behind.
/// </summary>
public sealed class IsCurrentTrackConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        return values.Length == 2 && values[0] is TrackModel item && values[1] is TrackModel current &&
               string.Equals(item.FilePath, current.FilePath, StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
