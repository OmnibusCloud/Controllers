using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// What a package of a check returns for one item: its row, and where its export is. The row states the
/// export's digest and size; the blob that holds it is the platform's matter and no part of a row.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
internal sealed partial class ProofCheckRowData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCheckRowData other)
            return false;

        return Row.Check(other.Row)
               && Export.Check(other.Export);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCheckRowData Clone()
    {
        return new ProofCheckRowData
        {
            Row = Row.Clone(),
            Export = Export?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary>The row.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public ProofResultData Row { get; set; } = new();

    /// <summary>The export of an accepted item; null when there is none.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public ProofExportBlobData? Export { get; set; }

    #endregion
}
