using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Helpers.Converters;

public sealed class LayoutFlowDirectionConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is LayoutFlowDirection.RightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is FlowDirection.RightToLeft
            ? LayoutFlowDirection.RightToLeft
            : LayoutFlowDirection.LeftToRight;
}
