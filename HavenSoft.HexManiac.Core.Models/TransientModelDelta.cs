namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Represents a non-data change that should not remove zero-pointer runs.
/// This change is transient, so we expect those runs to have new pointers added before the end of the operation.
/// </summary>
public class TransientModelDelta : NoDataChangeDeltaModel
{
}
