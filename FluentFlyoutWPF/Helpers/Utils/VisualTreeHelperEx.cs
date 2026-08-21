using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Visual Tree Traversal Helper

public static class VisualTreeHelperEx
{
    #region Ancestor Discovery

    public static T? FindAncestor<T>(
        DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match)
            {
                return match;
            }

            current = GetParent(current);
        }

        return null;
    }

    #endregion

    #region Visual & Logical Parent Resolution

    private static DependencyObject? GetParent(
        DependencyObject current)
    {
        if (current is Visual or Visual3D)
        {
            try
            {
                return VisualTreeHelper.GetParent(current) ??
                       LogicalTreeHelper.GetParent(current);
            }
            catch (InvalidOperationException)
            {
                return LogicalTreeHelper.GetParent(current);
            }
        }

        return LogicalTreeHelper.GetParent(current);
    }

    #endregion
}

#endregion
