using System.Globalization;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The steps of a preparation as a person reads them, and how far each one is in the whole: a machine's
/// user sees these words for the minutes the first preparation takes, so they say what is fetched, how
/// much of it, and what is done with it.
/// </summary>
internal static class ProofNodeProgressSteps
{
    #region Constants

    private const string PREPARING = "preparing Lean and Mathlib: ";
    private const double MEGABYTE = 1e6;

    /// <summary>The steps in the order they are taken, each with its part of the whole: by the minutes they take on a common line and a common disk.</summary>
    private static readonly (ProofProfilePartKind Part, ProofProfileStage Stage, double Share)[] STEPS =
    [
        (ProofProfilePartKind.Toolchain, ProofProfileStage.Fetch, 0.25),
        (ProofProfilePartKind.Toolchain, ProofProfileStage.Unpack, 0.10),
        (ProofProfilePartKind.Toolchain, ProofProfileStage.Verify, 0.05),
        (ProofProfilePartKind.Library, ProofProfileStage.Fetch, 0.25),
        (ProofProfilePartKind.Library, ProofProfileStage.Unpack, 0.15),
        (ProofProfilePartKind.Library, ProofProfileStage.Verify, 0.10),
        (ProofProfilePartKind.Module, ProofProfileStage.Build, 0.02),
        (ProofProfilePartKind.Loop, ProofProfileStage.Build, 0.06),
        (ProofProfilePartKind.Which, ProofProfileStage.Build, 0.02)
    ];

    #endregion

    #region Functions

    /// <summary>
    /// A step in words.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="stage">What is done with it.</param>
    /// <param name="done">The bytes done.</param>
    /// <param name="total">The bytes in all; 0: the step is not counted in bytes.</param>
    /// <returns>The words.</returns>
    public static string Words(ProofProfilePartKind part, ProofProfileStage stage, long done = 0, long total = 0)
    {
        var words = PREPARING + stage switch
        {
            ProofProfileStage.Wait => "waiting for another preparation on this machine",
            ProofProfileStage.Look => "looking at what is here already",
            ProofProfileStage.Fetch => "fetching " + Name(part),
            ProofProfileStage.Unpack => "unpacking " + Name(part),
            ProofProfileStage.Verify => "checking " + Name(part),
            _ => "building " + Name(part)
        };
        return total <= 0 ? words : words + string.Create(CultureInfo.InvariantCulture, $", {done / MEGABYTE:F0} of {total / MEGABYTE:F0} MB");
    }

    /// <summary>
    /// How far a preparation of a whole profile is at a place in one of its steps.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="stage">What is done with it.</param>
    /// <param name="done">How far the step is, from 0 to 1.</param>
    /// <returns>From 0 to 1.</returns>
    public static double Fraction(ProofProfilePartKind part, ProofProfileStage stage, double done)
    {
        var at = Array.FindIndex(STEPS, step => step.Part == part && step.Stage == stage);
        return at < 0 ? 0 : STEPS.Take(at).Sum(step => step.Share) + STEPS[at].Share * Math.Clamp(done, 0, 1);
    }

    #endregion

    #region Tools

    private static string Name(ProofProfilePartKind part)
    {
        return part switch
        {
            ProofProfilePartKind.Toolchain => "Lean",
            ProofProfilePartKind.Library => "Mathlib",
            ProofProfilePartKind.Module => "the controller's Lean module",
            ProofProfilePartKind.Loop => "the program that runs proofs",
            ProofProfilePartKind.StatementCheck => "the program of the statement check",
            ProofProfilePartKind.Release => "the revision's Lean",
            ProofProfilePartKind.Cache => "the revision's Mathlib",
            ProofProfilePartKind.Git => "git",
            _ => "the program a confirmation asks"
        };
    }

    #endregion
}
