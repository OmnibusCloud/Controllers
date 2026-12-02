using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// One fan-out of a run, as the integrity document records it: its round, the packages it sent, the
/// copies a package was asked for, the packages asked for that many, the packages that came back with
/// them, and those no taken answer came back for.
/// </summary>
public sealed class ProofFanOutData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofFanOutData other)
            return false;

        return Round.Is(other.Round)
               && Packages.Is(other.Packages)
               && Copies.Is(other.Copies)
               && Selected.Is(other.Selected)
               && Complete.Is(other.Complete)
               && Unanswered.Is(other.Unanswered);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofFanOutData Clone()
    {
        return new ProofFanOutData
        {
            Round = Round,
            Packages = Packages,
            Copies = Copies,
            Selected = Selected,
            Complete = Complete,
            Unanswered = Unanswered
        };
    }

    #endregion

    #region Properties

    /// <summary><c>round</c>: <c>main</c>, <c>repair</c> or <c>dispute</c>.</summary>
    [ToString]
    public string Round { get; set; } = "";

    /// <summary><c>packages</c>.</summary>
    [ToString]
    public int Packages { get; set; }

    /// <summary><c>copies</c>: the answers a package was asked for.</summary>
    [ToString]
    public int Copies { get; set; }

    /// <summary><c>selected</c>: the packages asked for that many answers.</summary>
    [ToString]
    public int Selected { get; set; }

    /// <summary><c>complete</c>: the packages that came back with that many taken answers.</summary>
    [ToString]
    public int Complete { get; set; }

    /// <summary><c>unanswered</c>: the packages no taken answer came back for.</summary>
    [ToString]
    public int Unanswered { get; set; }

    #endregion
}
