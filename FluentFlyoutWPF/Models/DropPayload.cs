using System.Collections.Generic;

namespace FluentFlyoutWPF.Models;

#region Drop Operations

public enum DropOperation
{
    None,
    FileImport,
    Reorder
}

#endregion

#region Drop Payload Data

public class DropPayload
{
    #region Properties

    public IReadOnlyList<string>? Files { get; set; }
    public IReadOnlyList<int>? MovedIndices { get; set; }
    public int? TargetIndex { get; set; }
    public DropOperation Operation { get; set; }

    #endregion
}

#endregion
