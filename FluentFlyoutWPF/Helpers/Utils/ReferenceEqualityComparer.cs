using FluentFlyoutWPF.Models;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Track Reference Equality Comparer

internal sealed class TrackReferenceEqualityComparer : IEqualityComparer<TrackModel>
{
    #region Singleton Instance

    public static readonly TrackReferenceEqualityComparer Instance = new();

    private TrackReferenceEqualityComparer()
    {
    }

    #endregion

    #region Equality Comparison Operations

    public bool Equals(
        TrackModel? x,
        TrackModel? y) =>
        ReferenceEquals(x, y);

    public int GetHashCode(
        TrackModel obj) =>
        RuntimeHelpers.GetHashCode(obj);

    #endregion
}

#endregion
