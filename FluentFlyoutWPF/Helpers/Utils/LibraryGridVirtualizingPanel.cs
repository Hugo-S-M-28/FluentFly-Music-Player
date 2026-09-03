// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Contracts;

namespace FluentFlyoutWPF.Helpers.Utils;

public sealed class LibraryGridVirtualizingPanel : VirtualizingPanel, IScrollInfo, ILibraryGridMetrics
{
    #region Dependency Properties & Metric Accessors

    public static readonly DependencyProperty ItemWidthProperty = DependencyProperty.Register(
        nameof(ItemWidth), typeof(double), typeof(LibraryGridVirtualizingPanel),
        new FrameworkPropertyMetadata(180d, FrameworkPropertyMetadataOptions.AffectsMeasure, OnLayoutPropertyChanged),
        value => (double)value > 0 && double.IsFinite((double)value));

    public static readonly DependencyProperty ItemHeightProperty = DependencyProperty.Register(
        nameof(ItemHeight), typeof(double), typeof(LibraryGridVirtualizingPanel),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure, OnLayoutPropertyChanged),
        value => double.IsNaN((double)value) || ((double)value > 0 && double.IsFinite((double)value)));

    public static readonly DependencyProperty CacheRowsProperty = DependencyProperty.Register(
        nameof(CacheRows), typeof(int), typeof(LibraryGridVirtualizingPanel),
        new FrameworkPropertyMetadata(2, FrameworkPropertyMetadataOptions.AffectsMeasure, OnLayoutPropertyChanged),
        value => (int)value >= 0);

    public static readonly DependencyProperty FullWidthMemberPathProperty = DependencyProperty.Register(
        nameof(FullWidthMemberPath), typeof(string), typeof(LibraryGridVirtualizingPanel),
        new FrameworkPropertyMetadata("IsHeader", FrameworkPropertyMetadataOptions.AffectsMeasure, OnLayoutPropertyChanged));

    public static readonly DependencyProperty HeaderHeightProperty = DependencyProperty.Register(
        nameof(HeaderHeight), typeof(double), typeof(LibraryGridVirtualizingPanel),
        new FrameworkPropertyMetadata(52d, FrameworkPropertyMetadataOptions.AffectsMeasure, OnLayoutPropertyChanged),
        value => (double)value >= 0 && double.IsFinite((double)value));

    private Size _extent;
    private Size _viewport;
    private Point _offset;
    private readonly List<Rect> _itemBounds = new();
    private readonly LibraryGridLayoutEngine _layoutEngine = new();

    public double ItemWidth
    {
        get => (double)GetValue(ItemWidthProperty);
        set => SetValue(ItemWidthProperty, value);
    }

    public double ItemHeight
    {
        get => (double)GetValue(ItemHeightProperty);
        set => SetValue(ItemHeightProperty, value);
    }

    public int CacheRows
    {
        get => (int)GetValue(CacheRowsProperty);
        set => SetValue(CacheRowsProperty, value);
    }

    public string FullWidthMemberPath
    {
        get => (string)GetValue(FullWidthMemberPathProperty);
        set => SetValue(FullWidthMemberPathProperty, value);
    }

    public double HeaderHeight
    {
        get => (double)GetValue(HeaderHeightProperty);
        set => SetValue(HeaderHeightProperty, value);
    }

    public double CellWidth => ItemWidth + 16d;
    public double CellHeight => double.IsNaN(ItemHeight) ? ItemWidth + 104d : ItemHeight;
    public int Columns => Math.Max(1, (int)Math.Floor(Math.Max(CellWidth, _viewport.Width) / CellWidth));
    internal int RealizedItemCount => InternalChildren.Count;
    public IReadOnlyList<Rect> ItemBounds => _itemBounds;

    #endregion

    #region Layout Lifecycle (Measure & Virtualization)

    protected override Size MeasureOverride(Size availableSize)
    {
        var itemsOwner = ItemsControl.GetItemsOwner(this);
        int itemCount = itemsOwner?.Items.Count ?? 0;
        double availableWidth = double.IsFinite(availableSize.Width)
            ? Math.Max(CellWidth, availableSize.Width)
            : CellWidth;

        double viewportHeight;
        if (double.IsFinite(availableSize.Height))
        {
            viewportHeight = Math.Max(0, availableSize.Height);
        }
        else if (ScrollOwner != null && ScrollOwner.RenderSize.Height > 0)
        {
            viewportHeight = ScrollOwner.RenderSize.Height;
        }
        else if (ScrollOwner != null && ScrollOwner.ActualHeight > 0)
        {
            viewportHeight = ScrollOwner.ActualHeight;
        }
        else
        {
            viewportHeight = Math.Max(CellHeight * 4, 800d);
        }

        Size extentSize = _layoutEngine.CalculateLayout(
            itemsOwner,
            availableWidth,
            viewportHeight,
            CellWidth,
            CellHeight,
            HeaderHeight,
            FullWidthMemberPath,
            _itemBounds);

        UpdateScrollInfo(extentSize, new Size(availableWidth, viewportHeight));

        if (itemCount == 0)
        {
            CleanUpItems(0, -1);
            return CalculateDesiredSize(availableSize, extentSize, viewportHeight);
        }

        double cacheHeight = CacheRows * CellHeight;
        double minVisibleY = Math.Max(0, _offset.Y - cacheHeight);
        double maxVisibleY = _offset.Y + viewportHeight + cacheHeight;

        int firstIndex = -1;
        int lastIndex = -1;

        for (int i = 0; i < _itemBounds.Count; i++)
        {
            Rect bounds = _itemBounds[i];
            if (bounds.Bottom >= minVisibleY && bounds.Top <= maxVisibleY)
            {
                if (firstIndex < 0)
                {
                    firstIndex = i;
                }
                lastIndex = i;
            }
            else if (firstIndex >= 0 && bounds.Top > maxVisibleY)
            {
                break;
            }
        }

        if (firstIndex < 0 || lastIndex < firstIndex)
        {
            CleanUpItems(0, -1);
            return CalculateDesiredSize(availableSize, extentSize, viewportHeight);
        }

        IItemContainerGenerator? generator = ResolveGenerator();
        if (generator is null)
        {
            return CalculateDesiredSize(availableSize, extentSize, viewportHeight);
        }

        // Limpiar elementos fuera de rango antes de generar para poblar el pool de reciclaje
        CleanUpItems(firstIndex, lastIndex);

        GeneratorPosition startPosition = generator.GeneratorPositionFromIndex(firstIndex);
        int childIndex = startPosition.Offset == 0 ? startPosition.Index : startPosition.Index + 1;

        using (generator.StartAt(startPosition, GeneratorDirection.Forward, true))
        {
            for (int itemIndex = firstIndex; itemIndex <= lastIndex; itemIndex++, childIndex++)
            {
                bool newlyRealized;
                if (generator.GenerateNext(out newlyRealized) is not UIElement child)
                {
                    continue;
                }

                if (newlyRealized)
                {
                    if (childIndex >= InternalChildren.Count)
                    {
                        AddInternalChild(child);
                    }
                    else
                    {
                        InsertInternalChild(childIndex, child);
                    }

                    generator.PrepareItemContainer(child);
                }
                else
                {
                    int existingIndex = InternalChildren.IndexOf(child);
                    if (existingIndex < 0)
                    {
                        if (childIndex >= InternalChildren.Count)
                        {
                            AddInternalChild(child);
                        }
                        else
                        {
                            InsertInternalChild(childIndex, child);
                        }

                        generator.PrepareItemContainer(child);
                    }
                    else if (existingIndex != childIndex)
                    {
                        RemoveInternalChildRange(existingIndex, 1);
                        if (childIndex >= InternalChildren.Count)
                        {
                            AddInternalChild(child);
                        }
                        else
                        {
                            InsertInternalChild(childIndex, child);
                        }
                    }
                }

                Rect bounds = _itemBounds[itemIndex];
                child.Measure(new Size(bounds.Width, bounds.Height));
            }
        }

        CleanUpItems(firstIndex, lastIndex);
        return CalculateDesiredSize(availableSize, extentSize, viewportHeight);
    }

    private Size CalculateDesiredSize(Size availableSize, Size extentSize, double viewportHeight)
    {
        double width = double.IsFinite(availableSize.Width)
            ? Math.Max(0, availableSize.Width)
            : Math.Max(CellWidth, extentSize.Width);

        double height;
        if (double.IsFinite(availableSize.Height))
        {
            height = Math.Max(0, availableSize.Height);
        }
        else if (ScrollOwner != null)
        {
            height = Math.Min(viewportHeight, extentSize.Height);
        }
        else
        {
            height = Math.Max(0, extentSize.Height);
        }

        return new Size(
            double.IsFinite(width) ? Math.Max(0, width) : CellWidth,
            double.IsFinite(height) ? Math.Max(0, height) : CellHeight);
    }

    #endregion

    #region Layout Lifecycle (Arrange)

    protected override Size ArrangeOverride(Size finalSize)
    {
        IItemContainerGenerator? generator = ResolveGenerator();
        if (generator is null)
        {
            return finalSize;
        }

        for (int i = 0; i < InternalChildren.Count; i++)
        {
            UIElement child = InternalChildren[i];
            int itemIndex = generator.IndexFromGeneratorPosition(
                new GeneratorPosition(i, 0));

            if (itemIndex >= 0 && itemIndex < _itemBounds.Count)
            {
                Rect bounds = _itemBounds[itemIndex];
                child.Arrange(new Rect(
                    bounds.X - _offset.X,
                    bounds.Y - _offset.Y,
                    bounds.Width,
                    bounds.Height));
            }
        }

        double width = double.IsFinite(finalSize.Width) ? Math.Max(0, finalSize.Width) : _extent.Width;
        double height = double.IsFinite(finalSize.Height) ? Math.Max(0, finalSize.Height) : _extent.Height;
        return new Size(
            double.IsFinite(width) ? Math.Max(0, width) : 0,
            double.IsFinite(height) ? Math.Max(0, height) : 0);
    }

    #endregion

    #region Container Realization & Recycling Pipeline

    protected override void BringIndexIntoView(int index)
    {
        if (index < 0 || index >= _itemBounds.Count)
        {
            return;
        }

        Rect bounds = _itemBounds[index];
        if (bounds.Top < VerticalOffset)
        {
            SetVerticalOffset(bounds.Top);
        }
        else if (bounds.Bottom > VerticalOffset + ViewportHeight)
        {
            SetVerticalOffset(bounds.Bottom - ViewportHeight);
        }
    }

    private void CleanUpItems(int firstIndex, int lastIndex)
    {
        IItemContainerGenerator? generator = ResolveGenerator();
        if (generator is null)
        {
            return;
        }

        IRecyclingItemContainerGenerator? recyclingGenerator = generator as IRecyclingItemContainerGenerator;
        for (int childIndex = InternalChildren.Count - 1; childIndex >= 0; childIndex--)
        {
            GeneratorPosition position = new(childIndex, 0);
            int itemIndex = generator.IndexFromGeneratorPosition(position);
            if (itemIndex < 0)
            {
                continue;
            }
            if (itemIndex >= firstIndex && itemIndex <= lastIndex)
            {
                continue;
            }

            if (recyclingGenerator is not null)
            {
                recyclingGenerator.Recycle(position, 1);
            }
            else
            {
                generator.Remove(position, 1);
            }
            RemoveInternalChildRange(childIndex, 1);
        }
    }

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var panel = (LibraryGridVirtualizingPanel)d;
        if (e.Property == FullWidthMemberPathProperty)
        {
            panel._layoutEngine.ClearHeaderPropertyCache();
        }
        panel.InvalidateMeasure();
    }

    private IItemContainerGenerator? ResolveGenerator()
        => ItemContainerGenerator ?? ItemsControl.GetItemsOwner(this)?.ItemContainerGenerator;

    #endregion

    #region IScrollInfo Implementation & Navigation Dispatcher

    private void UpdateScrollInfo(Size extent, Size viewport)
    {
        bool changed = extent != _extent || viewport != _viewport;
        _extent = extent;
        _viewport = viewport;
        SetHorizontalOffset(_offset.X);
        SetVerticalOffset(_offset.Y);
        if (changed)
        {
            ScrollOwner?.InvalidateScrollInfo();
        }
    }

    public bool CanHorizontallyScroll { get; set; }
    public bool CanVerticallyScroll { get; set; } = true;
    public double ExtentWidth => _extent.Width;
    public double ExtentHeight => _extent.Height;
    public double ViewportWidth => _viewport.Width;
    public double ViewportHeight => _viewport.Height;
    public double HorizontalOffset => _offset.X;
    public double VerticalOffset => _offset.Y;
    public ScrollViewer? ScrollOwner { get; set; }

    public void LineUp() => SetVerticalOffset(VerticalOffset - 24d);
    public void LineDown() => SetVerticalOffset(VerticalOffset + 24d);
    public void LineLeft() => SetHorizontalOffset(HorizontalOffset - 24d);
    public void LineRight() => SetHorizontalOffset(HorizontalOffset + 24d);
    public void MouseWheelUp() => SetVerticalOffset(VerticalOffset - (CellHeight / 2d));
    public void MouseWheelDown() => SetVerticalOffset(VerticalOffset + (CellHeight / 2d));
    public void MouseWheelLeft() => SetHorizontalOffset(HorizontalOffset - (CellWidth / 2d));
    public void MouseWheelRight() => SetHorizontalOffset(HorizontalOffset + (CellWidth / 2d));
    public void PageUp() => SetVerticalOffset(VerticalOffset - ViewportHeight);
    public void PageDown() => SetVerticalOffset(VerticalOffset + ViewportHeight);
    public void PageLeft() => SetHorizontalOffset(HorizontalOffset - ViewportWidth);
    public void PageRight() => SetHorizontalOffset(HorizontalOffset + ViewportWidth);

    public Rect MakeVisible(Visual visual, Rect rectangle)
    {
        IItemContainerGenerator? generator = ResolveGenerator();
        if (visual is UIElement element && generator is not null)
        {
            int childIndex = InternalChildren.IndexOf(element);
            if (childIndex >= 0)
            {
                BringIndexIntoView(generator.IndexFromGeneratorPosition(
                    new GeneratorPosition(childIndex, 0)));
            }
        }
        return rectangle;
    }

    public void SetHorizontalOffset(double offset)
    {
        double coerced = CanHorizontallyScroll
            ? Math.Clamp(offset, 0, Math.Max(0, ExtentWidth - ViewportWidth))
            : 0;
        if (Math.Abs(coerced - _offset.X) < 0.1)
        {
            return;
        }
        _offset.X = coerced;
        ScrollOwner?.InvalidateScrollInfo();
        InvalidateArrange();
    }

    public void SetVerticalOffset(double offset)
    {
        double coerced = Math.Clamp(offset, 0, Math.Max(0, ExtentHeight - ViewportHeight));
        if (Math.Abs(coerced - _offset.Y) < 0.1)
        {
            return;
        }
        _offset.Y = coerced;
        ScrollOwner?.InvalidateScrollInfo();
        InvalidateMeasure();
    }

    #endregion
}
