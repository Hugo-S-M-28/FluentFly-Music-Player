using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Views.Controls;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class LibraryGridVirtualizingPanelTests
{
    [Fact]
    public void LibraryGridVirtualizingPanel_RealizesOnlyViewportAndCacheAcrossLargeCollection()
    {
        RunOnSta(() =>
        {
            List<LibraryItemEntry> entries = BuildEntries(10_000);
            ListView listView = CreateListView(entries, 640, 480);
            ScrollViewer.SetCanContentScroll(listView, true);
            VirtualizingPanel.SetIsVirtualizing(listView, true);
            VirtualizingPanel.SetVirtualizationMode(listView, VirtualizationMode.Recycling);

            var panelFactory = new FrameworkElementFactory(typeof(LibraryGridVirtualizingPanel));
            panelFactory.SetValue(LibraryGridVirtualizingPanel.ItemWidthProperty, 100d);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.ItemHeightProperty, 100d);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.HeaderHeightProperty, 52d);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.CacheRowsProperty, 2);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.FullWidthMemberPathProperty, "IsHeader");
            listView.ItemsPanel = new ItemsPanelTemplate(panelFactory);

            Window window = CreateHostWindow(listView, 640, 480);
            try
            {
                window.Show();
                window.UpdateLayout();

                LibraryGridVirtualizingPanel panel = Assert.IsType<LibraryGridVirtualizingPanel>(
                    FindDescendant<LibraryGridVirtualizingPanel>(listView));
                Assert.Equal(entries.Count, panel.ItemBounds.Count);
                Assert.Equal(panel.ViewportWidth, panel.ItemBounds[0].Width);
                Assert.Equal(52, panel.ItemBounds[0].Height);
                Assert.InRange(panel.RealizedItemCount, 1, 80);

                panel.SetVerticalOffset(panel.ExtentHeight / 2);
                listView.UpdateLayout();
                Assert.InRange(panel.RealizedItemCount, 1, 90);

                listView.ScrollIntoView(entries[^1]);
                listView.UpdateLayout();
                Assert.InRange(panel.RealizedItemCount, 1, 80);
                Assert.True(panel.VerticalOffset > panel.ViewportHeight);
                Assert.NotNull(listView.ItemContainerGenerator.ContainerFromItem(entries[^1]));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void LibraryGridVirtualizingPanel_ReflowsHeadersAndCardsWhenWidthChanges()
    {
        RunOnSta(() =>
        {
            ListView listView = CreateListView(BuildEntries(30), 640, 480);
            ScrollViewer.SetCanContentScroll(listView, true);
            var panelFactory = new FrameworkElementFactory(typeof(LibraryGridVirtualizingPanel));
            panelFactory.SetValue(LibraryGridVirtualizingPanel.ItemWidthProperty, 100d);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.ItemHeightProperty, 100d);
            listView.ItemsPanel = new ItemsPanelTemplate(panelFactory);

            Window window = CreateHostWindow(listView, 640, 480);
            try
            {
                window.Show();
                window.UpdateLayout();
                LibraryGridVirtualizingPanel panel = Assert.IsType<LibraryGridVirtualizingPanel>(
                    FindDescendant<LibraryGridVirtualizingPanel>(listView));
                double wideSecondRowTop = panel.ItemBounds[6].Top;

                listView.Width = 360;
                window.Width = 360;
                window.UpdateLayout();

                Assert.Equal(panel.ViewportWidth, panel.ItemBounds[0].Width);
                Assert.True(panel.ItemBounds[6].Top > wideSecondRowTop);

                panel.ItemWidth = 80;
                window.UpdateLayout();
                Assert.Equal(96, panel.CellWidth);

                IReadOnlyList<LibraryItemEntry> replacement = BuildEntries(60);
                listView.ItemsSource = replacement;
                window.UpdateLayout();
                Assert.Equal(replacement.Count, panel.ItemBounds.Count);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void RoundedClipBehavior_ClampsRadiusToHalfOfTheShortestSide()
    {
        RunOnSta(() =>
        {
            var border = new Border
            {
                Width = 32,
                Height = 20
            };

            border.Measure(new Size(32, 20));
            border.Arrange(new Rect(0, 0, 32, 20));
            RoundedClipBehavior.SetRadius(border, 32);

            var clip = Assert.IsType<RectangleGeometry>(border.Clip);
            Assert.Equal(new Rect(0, 0, 32, 20), clip.Rect);
            Assert.Equal(10, clip.RadiusX);
            Assert.Equal(10, clip.RadiusY);
            Assert.True(clip.IsFrozen);
        });
    }

    [Fact]
    public void LibraryGridVirtualizingPanel_Measure_NeverReturnsPositiveInfinityWhenPassedInfinityConstraint()
    {
        RunOnSta(() =>
        {
            var panel = new LibraryGridVirtualizingPanel
            {
                ItemWidth = 100d,
                ItemHeight = 100d,
                HeaderHeight = 52d
            };

            // Test 1: Medición de panel aislado sin elementos con infinito
            panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(double.IsFinite(panel.DesiredSize.Width));
            Assert.True(double.IsFinite(panel.DesiredSize.Height));

            panel.Measure(new Size(640, double.PositiveInfinity));
            Assert.True(double.IsFinite(panel.DesiredSize.Width));
            Assert.True(double.IsFinite(panel.DesiredSize.Height));

            panel.Measure(new Size(double.PositiveInfinity, 480));
            Assert.True(double.IsFinite(panel.DesiredSize.Width));
            Assert.True(double.IsFinite(panel.DesiredSize.Height));

            // Test 2: Medición dentro de ListView con elementos pasando restricción infinita
            ListView listView = CreateListView(BuildEntries(25), double.NaN, double.NaN);
            var panelFactory = new FrameworkElementFactory(typeof(LibraryGridVirtualizingPanel));
            panelFactory.SetValue(LibraryGridVirtualizingPanel.ItemWidthProperty, 100d);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.ItemHeightProperty, 100d);
            listView.ItemsPanel = new ItemsPanelTemplate(panelFactory);

            listView.Measure(new Size(640, double.PositiveInfinity));
            Assert.True(double.IsFinite(listView.DesiredSize.Width));
            Assert.True(double.IsFinite(listView.DesiredSize.Height));

            listView.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(double.IsFinite(listView.DesiredSize.Width));
            Assert.True(double.IsFinite(listView.DesiredSize.Height));
        });
    }

    [Fact]
    public void LibraryGridVirtualizingPanel_Recycling_CorrectlyPreparesAndArrangesHeadersAndCards()
    {
        RunOnSta(() =>
        {
            List<LibraryItemEntry> entries = new();
            for (int i = 0; i < 50; i++)
            {
                if (i % 10 == 0)
                {
                    entries.Add(new LibraryGroupHeaderEntry(((char)('A' + (i / 10))).ToString()));
                }
                entries.Add(new LibraryAlbumEntry(new LibraryAlbum { Title = $"Album {i}" }));
            }

            ListView listView = CreateListView(entries, 640, 480);
            ScrollViewer.SetCanContentScroll(listView, true);
            VirtualizingPanel.SetIsVirtualizing(listView, true);
            VirtualizingPanel.SetVirtualizationMode(listView, VirtualizationMode.Recycling);

            var panelFactory = new FrameworkElementFactory(typeof(LibraryGridVirtualizingPanel));
            panelFactory.SetValue(LibraryGridVirtualizingPanel.ItemWidthProperty, 100d);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.ItemHeightProperty, 100d);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.HeaderHeightProperty, 52d);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.CacheRowsProperty, 2);
            panelFactory.SetValue(LibraryGridVirtualizingPanel.FullWidthMemberPathProperty, "IsHeader");
            listView.ItemsPanel = new ItemsPanelTemplate(panelFactory);

            Window window = CreateHostWindow(listView, 640, 480);
            try
            {
                window.Show();
                window.UpdateLayout();

                LibraryGridVirtualizingPanel panel = Assert.IsType<LibraryGridVirtualizingPanel>(
                    FindDescendant<LibraryGridVirtualizingPanel>(listView));

                // Verificar que el encabezado 'A' (índice 0) tiene el ancho completo del viewport
                Assert.Equal(panel.ViewportWidth, panel.ItemBounds[0].Width);
                Assert.Equal(52d, panel.ItemBounds[0].Height);

                // Desplazarse hacia abajo pasando el primer encabezado
                panel.SetVerticalOffset(300d);
                listView.UpdateLayout();

                // Verificar que no se corrompe el conteo de elementos y el panel sigue respondiendo
                Assert.True(panel.RealizedItemCount > 0);
                Assert.InRange(panel.RealizedItemCount, 1, 60);

                // Desplazarse de regreso al inicio
                panel.SetVerticalOffset(0);
                listView.UpdateLayout();

                Assert.Equal(panel.ViewportWidth, panel.ItemBounds[0].Width);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static List<LibraryItemEntry> BuildEntries(int cardCount)
    {
        var result = new List<LibraryItemEntry>(cardCount + 26);
        for (int index = 0; index < cardCount; index++)
        {
            if (index % 400 == 0)
            {
                result.Add(new LibraryGroupHeaderEntry(((char)('A' + ((index / 400) % 26))).ToString()));
            }
            result.Add(new LibraryAlbumEntry(new LibraryAlbum { Title = $"Album {index}" }));
        }
        return result;
    }

    private static ListView CreateListView(
        IReadOnlyList<LibraryItemEntry> entries,
        double width,
        double height)
    {
        var scrollViewerFactory = new FrameworkElementFactory(typeof(ScrollViewer));
        scrollViewerFactory.Name = "PART_ScrollViewer";
        scrollViewerFactory.SetValue(ScrollViewer.CanContentScrollProperty, true);
        scrollViewerFactory.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        scrollViewerFactory.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));

        return new ListView
        {
            ItemsSource = entries,
            Width = width,
            Height = height,
            Template = new ControlTemplate(typeof(ListView)) { VisualTree = scrollViewerFactory }
        };
    }

    private static Window CreateHostWindow(UIElement content, double width, double height) => new()
    {
        Content = content,
        Width = width,
        Height = height,
        Left = -10_000,
        Top = -10_000,
        ShowActivated = false,
        ShowInTaskbar = false,
        WindowStyle = WindowStyle.None
    };

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int index = 0; index < count; index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, index);
            if (child is T result)
            {
                return result;
            }
            if (FindDescendant<T>(child) is T descendant)
            {
                return descendant;
            }
        }
        return null;
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
    }
}
