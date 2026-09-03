using System;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Helpers.Utils;

/// <summary>
/// Un panel Grid uniforme que centra horizontalmente las filas incompletas de elementos.
/// </summary>
public class CenteredUniformGrid : Panel
{
    #region Dependency Properties & Accessors

    public static readonly DependencyProperty ColumnsProperty =
        DependencyProperty.Register(
            nameof(Columns),
            typeof(int),
            typeof(CenteredUniformGrid),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    #endregion

    #region Layout Lifecycle (MeasureOverride & ArrangeOverride)

    protected override Size MeasureOverride(Size constraint)
    {
        int count = InternalChildren.Count;
        if (count == 0)
        {
            return new Size(0, 0);
        }

        int columns = ResolveColumns(constraint.Width);
        int rows = (int)Math.Ceiling((double)count / columns);

        Size childConstraint = new Size(
            double.IsInfinity(constraint.Width) ? double.PositiveInfinity : constraint.Width / columns,
            double.IsInfinity(constraint.Height) ? double.PositiveInfinity : constraint.Height / rows);

        double maxChildWidth = 0;
        double maxChildHeight = 0;

        foreach (UIElement child in InternalChildren)
        {
            child.Measure(childConstraint);
            maxChildWidth = Math.Max(maxChildWidth, child.DesiredSize.Width);
            maxChildHeight = Math.Max(maxChildHeight, child.DesiredSize.Height);
        }

        double width = double.IsInfinity(constraint.Width) ? maxChildWidth * columns : constraint.Width;
        double height = maxChildHeight * rows;

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        int count = InternalChildren.Count;
        if (count == 0)
        {
            return arrangeSize;
        }

        int columns = ResolveColumns(arrangeSize.Width);
        int rows = (int)Math.Ceiling((double)count / columns);
        double columnWidth = arrangeSize.Width / columns;

        double maxChildHeight = 0;
        foreach (UIElement child in InternalChildren)
        {
            maxChildHeight = Math.Max(maxChildHeight, child.DesiredSize.Height);
        }

        for (int i = 0; i < count; i++)
        {
            int row = i / columns;
            int colInRow = i % columns;

            int itemsInRow = Math.Min(columns, count - (row * columns));
            double rowOffset = (arrangeSize.Width - (itemsInRow * columnWidth)) / 2.0;

            double x = rowOffset + (colInRow * columnWidth);
            double y = row * maxChildHeight;

            UIElement child = InternalChildren[i];
            child.Arrange(new Rect(x, y, columnWidth, maxChildHeight));
        }

        return arrangeSize;
    }

    #endregion

    #region Column Resolution & Responsive Breakpoints

    private int ResolveColumns(double availableWidth)
    {
        return Columns > 0
            ? Columns
            : ResponsiveLayoutMetrics.ResolveGridColumns(availableWidth);
    }

    #endregion
}
