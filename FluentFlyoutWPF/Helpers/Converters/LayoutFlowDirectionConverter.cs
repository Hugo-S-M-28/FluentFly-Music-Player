using FluentFlyoutWPF.Models;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FluentFlyoutWPF.Helpers.Converters;

#region Layout Flow Direction Converter

public sealed class LayoutFlowDirectionConverter : IValueConverter
{
    #region Flow Direction Bidirectional Mapping

    public object Convert(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        value is LayoutFlowDirection.RightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        value is FlowDirection.RightToLeft
            ? LayoutFlowDirection.RightToLeft
            : LayoutFlowDirection.LeftToRight;

    #endregion
}

#endregion
