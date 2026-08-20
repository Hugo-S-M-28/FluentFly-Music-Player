using System.Windows.Controls;
using System.Windows.Input;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class LibraryGridKeyboardBehaviorTests
{
    [Fact]
    public void Navigation_IgnoresHeadersAndPreservesLogicalOrder()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var listView = new ListView
                {
                    ItemsSource = new LibraryItemEntry[]
                    {
                        new LibraryGroupHeaderEntry("A"),
                        new LibraryAlbumEntry(new LibraryAlbum { Title = "A1" }),
                        new LibraryAlbumEntry(new LibraryAlbum { Title = "A2" }),
                        new LibraryGroupHeaderEntry("B"),
                        new LibraryAlbumEntry(new LibraryAlbum { Title = "B1" })
                    }
                };

                Assert.Equal(1, LibraryGridKeyboardBehavior.FindTargetIndex(listView, 0, Key.Home));
                Assert.Equal(4, LibraryGridKeyboardBehavior.FindTargetIndex(listView, 1, Key.End));
                Assert.Equal(4, LibraryGridKeyboardBehavior.FindTargetIndex(listView, 2, Key.Right));
                Assert.Equal(2, LibraryGridKeyboardBehavior.FindTargetIndex(listView, 4, Key.Left));
                Assert.Equal(4, LibraryGridKeyboardBehavior.FindTargetIndex(listView, 2, Key.Down));
                Assert.Equal(2, LibraryGridKeyboardBehavior.FindTargetIndex(listView, 4, Key.Up));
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
