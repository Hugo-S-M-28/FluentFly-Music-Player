using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Helpers.Utils;

public sealed class LibraryGridLayoutEngine
{
    #region Header Inspection State

    private readonly Dictionary<Type, PropertyInfo?> _isHeaderPropertyCache = new();

    #endregion

    #region Header Detection

    public bool CheckIsHeader(
        object? item,
        string propertyName)
    {
        if (item == null ||
            string.IsNullOrEmpty(propertyName))
        {
            return false;
        }

        if (item is Models.PagesModels.LibraryItemEntry entry &&
            propertyName ==
                nameof(Models.PagesModels.LibraryItemEntry.IsHeader))
        {
            return entry.IsHeader;
        }

        PropertyInfo? property =
            GetHeaderProperty(
                item.GetType(),
                propertyName);

        if (property == null ||
            !property.CanRead ||
            property.PropertyType != typeof(bool))
        {
            return false;
        }

        return property.GetValue(item) is true;
    }

    #endregion

    #region Header Reflection Cache

    private PropertyInfo? GetHeaderProperty(
        Type itemType,
        string propertyName)
    {
        if (_isHeaderPropertyCache.TryGetValue(
                itemType,
                out PropertyInfo? property))
        {
            return property;
        }

        property =
            itemType.GetProperty(
                propertyName,
                BindingFlags.Public |
                BindingFlags.Instance);

        _isHeaderPropertyCache[itemType] = property;

        return property;
    }

    public void ClearHeaderPropertyCache()
    {
        _isHeaderPropertyCache.Clear();
    }

    #endregion

    #region Grid Layout Calculation

    public Size CalculateLayout(
        ItemsControl? itemsOwner,
        double availableWidth,
        double availableHeight,
        double cellWidth,
        double cellHeight,
        double headerHeight,
        string fullWidthMemberPath,
        List<Rect> itemBoundsOut)
    {
        int itemCount =
            itemsOwner?.Items.Count ?? 0;

        double width =
            NormalizeAvailableWidth(
                availableWidth,
                cellWidth);

        PrepareBoundsBuffer(
            itemBoundsOut,
            itemCount);

        double currentX = 0;
        double currentY = 0;

        if (itemsOwner == null)
        {
            return new Size(width, currentY);
        }

        for (int index = 0;
             index < itemCount;
             index++)
        {
            object item =
                itemsOwner.Items[index];

            bool isHeader =
                CheckIsHeader(
                    item,
                    fullWidthMemberPath);

            if (isHeader)
            {
                PlaceHeader(
                    width,
                    headerHeight,
                    cellHeight,
                    itemBoundsOut,
                    ref currentX,
                    ref currentY);

                continue;
            }

            PlaceCard(
                width,
                cellWidth,
                cellHeight,
                itemBoundsOut,
                ref currentX,
                ref currentY);
        }

        if (currentX > 0)
        {
            currentY += cellHeight;
        }

        return new Size(
            width,
            currentY);
    }

    #endregion

    #region Header Placement

    private static void PlaceHeader(
        double width,
        double headerHeight,
        double cellHeight,
        List<Rect> itemBounds,
        ref double currentX,
        ref double currentY)
    {
        if (currentX > 0)
        {
            currentY += cellHeight;
            currentX = 0;
        }

        itemBounds.Add(
            new Rect(
                0,
                currentY,
                width,
                headerHeight));

        currentY += headerHeight;
        currentX = 0;
    }

    #endregion

    #region Card Placement

    private static void PlaceCard(
        double width,
        double cellWidth,
        double cellHeight,
        List<Rect> itemBounds,
        ref double currentX,
        ref double currentY)
    {
        if (currentX + cellWidth > width + 0.5 &&
            currentX > 0)
        {
            currentY += cellHeight;
            currentX = 0;
        }

        itemBounds.Add(
            new Rect(
                currentX,
                currentY,
                cellWidth,
                cellHeight));

        currentX += cellWidth;
    }

    #endregion

    #region Layout Input Normalization

    private static double NormalizeAvailableWidth(
        double availableWidth,
        double cellWidth)
    {
        return double.IsFinite(availableWidth)
            ? Math.Max(
                cellWidth,
                availableWidth)
            : cellWidth;
    }

    private static void PrepareBoundsBuffer(
        List<Rect> itemBounds,
        int itemCount)
    {
        itemBounds.Clear();

        itemBounds.Capacity =
            Math.Max(
                itemBounds.Capacity,
                itemCount);
    }

    #endregion
}
