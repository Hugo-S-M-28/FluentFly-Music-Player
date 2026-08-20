using System.Windows;
using System.Windows.Controls;
using FluentFlyoutWPF.Models.PagesModels;

namespace FluentFlyoutWPF.Helpers.Utils;

public class LibraryItemTemplateSelector : DataTemplateSelector
{
    public DataTemplate? HeaderTemplate { get; set; }
    public DataTemplate? AlbumTemplate { get; set; }
    public DataTemplate? ArtistTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container)
    {
        return item switch
        {
            LibraryGroupHeaderEntry => HeaderTemplate,
            LibraryAlbumEntry => AlbumTemplate,
            LibraryArtistEntry => ArtistTemplate,
            _ => base.SelectTemplate(item, container)
        };
    }
}
