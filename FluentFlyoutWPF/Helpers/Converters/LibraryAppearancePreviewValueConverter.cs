using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Library Appearance Preview Value Converter

public sealed class LibraryAppearancePreviewValueConverter : IValueConverter
{
    public object Convert(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        double numericValue =
            value is double candidate ? candidate : double.NaN;

        return (parameter as string) switch
        {
            "Grid" => LibraryAppearanceRules.GetGridPreviewSize(numericValue),
            "Track" => LibraryAppearanceRules.GetTrackPreviewSize(numericValue),
            "Corner" => LibraryAppearanceRules.GetCornerPreviewRadius(numericValue),
            _ => DependencyProperty.UnsetValue
        };
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();
}

#endregion
