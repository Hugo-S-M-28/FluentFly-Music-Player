using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Helpers;

public sealed class LibraryGridLayoutEngine
{
    private readonly Dictionary<Type, PropertyInfo?> _isHeaderPropertyCache = new();

    public void ClearHeaderPropertyCache() => _isHeaderPropertyCache.Clear();

    public bool CheckIsHeader(object item, string propertyName)
    {
        if (item == null || string.IsNullOrEmpty(propertyName))
        {
            return false;
        }

        if (item is Models.PagesModels.LibraryItemEntry entry && propertyName == nameof(Models.PagesModels.LibraryItemEntry.IsHeader))
        {
            return entry.IsHeader;
        }

        Type itemType = item.GetType();
        if (!_isHeaderPropertyCache.TryGetValue(itemType, out PropertyInfo? prop))
        {
            prop = itemType.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
            _isHeaderPropertyCache[itemType] = prop;
        }

        if (prop != null && prop.CanRead && prop.PropertyType == typeof(bool))
        {
            return (bool)prop.GetValue(item)!;
        }

        return false;
    }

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
        int itemCount = itemsOwner?.Items.Count ?? 0;
        double width = double.IsFinite(availableWidth)
            ? Math.Max(cellWidth, availableWidth)
            : cellWidth;

        itemBoundsOut.Clear();
        itemBoundsOut.Capacity = Math.Max(itemBoundsOut.Capacity, itemCount);

        double currentX = 0;
        double currentY = 0;

        if (itemsOwner != null)
        {
            for (int i = 0; i < itemCount; i++)
            {
                object item = itemsOwner.Items[i];
                bool isHeader = CheckIsHeader(item, fullWidthMemberPath);

                if (isHeader)
                {
                    if (currentX > 0)
                    {
                        currentY += cellHeight;
                        currentX = 0;
                    }

                    itemBoundsOut.Add(new Rect(0, currentY, width, headerHeight));
                    currentY += headerHeight;
                    currentX = 0;
                }
                else
                {
                    if (currentX + cellWidth > width + 0.5 && currentX > 0)
                    {
                        currentY += cellHeight;
                        currentX = 0;
                    }

                    itemBoundsOut.Add(new Rect(currentX, currentY, cellWidth, cellHeight));
                    currentX += cellWidth;
                }
            }

            if (currentX > 0)
            {
                currentY += cellHeight;
            }
        }

        return new Size(width, currentY);
    }
}
