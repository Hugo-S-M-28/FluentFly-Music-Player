using System;
using System.Globalization;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Equality To Boolean Converter

public class EqualityToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null || parameter == null)
            return false;

        if (Equals(value, parameter))
            return true;

        return string.Equals(value.ToString(), parameter.ToString(), StringComparison.Ordinal);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is true && parameter != null)
        {
            if (targetType == typeof(int) && int.TryParse(parameter.ToString(), out int intVal))
            {
                return intVal;
            }

            Type actualTargetType = Nullable.GetUnderlyingType(targetType) ?? targetType;
            if (actualTargetType.IsEnum && Enum.TryParse(actualTargetType, parameter.ToString(), out object? enumValue))
            {
                return enumValue;
            }

            return parameter;
        }
        return Binding.DoNothing;
    }
}

#endregion
