using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FluentFlyoutWPF.Views.Controls;
using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.Behaviors;

public static class LibraryGridKeyboardBehavior
{
    #region Attached Dependency Properties & Accessors

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(LibraryGridKeyboardBehavior),
        new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject element) =>
        (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) =>
        element.SetValue(IsEnabledProperty, value);

    #endregion

    #region Behavior Attachment & Event Hooking

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListView listView)
        {
            return;
        }

        listView.PreviewKeyDown -= OnPreviewKeyDown;
        if ((bool)e.NewValue)
        {
            listView.PreviewKeyDown += OnPreviewKeyDown;
        }
    }

    #endregion

    #region Keyboard Navigation & Directional Index Resolution

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not ListView listView ||
            e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End))
        {
            return;
        }

        int currentIndex = listView.SelectedIndex;
        if (currentIndex < 0 && e.OriginalSource is DependencyObject source)
        {
            currentIndex = listView.ItemContainerGenerator.IndexFromContainer(
                FindAncestor<ListViewItem>(source));
        }

        int targetIndex = FindTargetIndex(listView, currentIndex, e.Key);
        if (targetIndex < 0 || targetIndex == currentIndex)
        {
            return;
        }

        listView.SelectedIndex = targetIndex;
        listView.ScrollIntoView(listView.Items[targetIndex]);
        listView.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (listView.ItemContainerGenerator.ContainerFromIndex(targetIndex) is ListViewItem item)
            {
                item.Focus();
            }
        });
        e.Handled = true;
    }

    internal static int FindTargetIndex(ListView listView, int currentIndex, Key key)
    {
        var cardIndices = new List<int>();
        for (int i = 0; i < listView.Items.Count; i++)
        {
            if (listView.Items[i] is not LibraryGroupHeaderEntry)
            {
                cardIndices.Add(i);
            }
        }

        if (cardIndices.Count == 0)
        {
            return -1;
        }

        if (key == Key.Home)
        {
            return cardIndices[0];
        }
        if (key == Key.End)
        {
            return cardIndices[^1];
        }

        int cardPosition = cardIndices.IndexOf(currentIndex);
        if (cardPosition < 0)
        {
            return key is Key.Left or Key.Up ? cardIndices[^1] : cardIndices[0];
        }

        if (key == Key.Left)
        {
            return cardIndices[Math.Max(0, cardPosition - 1)];
        }
        if (key == Key.Right)
        {
            return cardIndices[Math.Min(cardIndices.Count - 1, cardPosition + 1)];
        }

        double itemWidth = FindDescendant<ILibraryGridMetrics>(listView)?.CellWidth ?? 196d;
        int columns = Math.Max(1, (int)Math.Floor(Math.Max(itemWidth, listView.ActualWidth) / itemWidth));
        List<List<int>> rows = BuildCardRows(listView, columns);
        for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            int columnIndex = rows[rowIndex].IndexOf(currentIndex);
            if (columnIndex < 0)
            {
                continue;
            }

            int targetRow = key == Key.Up ? rowIndex - 1 : rowIndex + 1;
            if (targetRow < 0 || targetRow >= rows.Count)
            {
                return currentIndex;
            }

            return rows[targetRow][Math.Min(columnIndex, rows[targetRow].Count - 1)];
        }

        return currentIndex;
    }

    private static List<List<int>> BuildCardRows(ListView listView, int columns)
    {
        var rows = new List<List<int>>();
        var currentRow = new List<int>(columns);
        for (int index = 0; index < listView.Items.Count; index++)
        {
            if (listView.Items[index] is LibraryGroupHeaderEntry)
            {
                FlushCurrentRow();
                continue;
            }

            currentRow.Add(index);
            if (currentRow.Count == columns)
            {
                FlushCurrentRow();
            }
        }
        FlushCurrentRow();
        return rows;

        void FlushCurrentRow()
        {
            if (currentRow.Count == 0)
            {
                return;
            }
            rows.Add(currentRow);
            currentRow = new List<int>(columns);
        }
    }

    #endregion

    #region Visual Tree Traversal Helpers

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match)
            {
                return match;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private static T? FindDescendant<T>(DependencyObject? current) where T : class
    {
        if (current == null)
        {
            return null;
        }

        int count = VisualTreeHelper.GetChildrenCount(current);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(current, i);
            if (child is T match)
            {
                return match;
            }

            T? nested = FindDescendant<T>(child);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    #endregion
}
