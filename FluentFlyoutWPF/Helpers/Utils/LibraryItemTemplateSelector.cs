using FluentFlyoutWPF.Models.PagesModels;
using System.Windows;
using System.Windows.Controls;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Library Item Template Selector

public class LibraryItemTemplateSelector : DataTemplateSelector
{
    #region Template Definitions

    public DataTemplate? HeaderTemplate { get; set; }
    public DataTemplate? AlbumTemplate { get; set; }
    public DataTemplate? ArtistTemplate { get; set; }

    #endregion

    #region Template Selection Engine

    public override DataTemplate? SelectTemplate(
        object item,
        DependencyObject container)
    {
        return item switch
        {
            LibraryGroupHeaderEntry => HeaderTemplate,
            LibraryAlbumEntry => AlbumTemplate,
            LibraryArtistEntry => ArtistTemplate,
            _ => base.SelectTemplate(item, container)
        };
    }

    #endregion
}

#endregion
