using System.Collections.Generic;
using System.Windows;

namespace FluentFlyoutWPF.Contracts;

#region Library Grid Metrics Contract

public interface ILibraryGridMetrics
{
    #region Grid Dimension Metrics

    double ItemWidth { get; }
    double ItemHeight { get; }
    double CellWidth { get; }
    double CellHeight { get; }
    double HeaderHeight { get; }
    int Columns { get; }

    #endregion

    #region Layout Placement Metrics

    IReadOnlyList<Rect> ItemBounds { get; }

    #endregion
}

#endregion
