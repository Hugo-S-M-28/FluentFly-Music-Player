using System.Collections.Generic;
using System.Windows;

namespace FluentFlyoutWPF.Contracts;

public interface ILibraryGridMetrics
{
    double ItemWidth { get; }
    double ItemHeight { get; }
    double CellWidth { get; }
    double CellHeight { get; }
    double HeaderHeight { get; }
    int Columns { get; }
    IReadOnlyList<Rect> ItemBounds { get; }
}
