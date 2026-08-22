using System;
using System.Globalization;
using System.Windows.Data;
using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Library Appearance Profile Modified Converter

public sealed class LibraryAppearanceIsModifiedConverter : IMultiValueConverter
{
    public object Convert(
        object[] values,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        if (values.Length < 3 ||
            values[0] is not double gridItemSize ||
            values[1] is not double trackIconSize ||
            values[2] is not double cornerRadius)
        {
            return false;
        }

        return !LibraryAppearanceRules.IsDefault(
            new LibraryAppearanceProfile(
                gridItemSize,
                trackIconSize,
                cornerRadius));
    }

    public object[] ConvertBack(
        object value,
        Type[] targetTypes,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();
}

#endregion
