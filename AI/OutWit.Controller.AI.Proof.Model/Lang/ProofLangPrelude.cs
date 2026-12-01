namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The names of the controller's own things in the text an item becomes: the module that
/// defines its two commands, the namespace a challenge is elaborated in, the commands, and the
/// labels they are given.
/// <para>
/// PROVISIONAL. The Lean module that defines these commands does not exist yet; whoever writes
/// it may rename them, and then renames them here. Nothing else in the package spells them.
/// </para>
/// </summary>
public static class ProofLangPrelude
{
    #region Constants

    /// <summary>The module an assembled text imports behind the profile's own: it defines the two commands.</summary>
    public const string MODULE = "WitProof";

    /// <summary>The namespace the challenge is elaborated in, so that its theorem and the solution's can stand in one environment under one name.</summary>
    public const string NAMESPACE = "WitProofChallenge";

    /// <summary>The command that elaborates the command behind it and reports what that cost.</summary>
    public const string MEASURE = "#wit_proof_measure";

    /// <summary>The command that reports what the solution declared, against the challenge's theorem.</summary>
    public const string REPORT = "#wit_proof_report";

    /// <summary>The label of the measured challenge.</summary>
    public const string CHALLENGE = "challenge";

    /// <summary>The label of the measured solution.</summary>
    public const string SOLUTION = "solution";

    #endregion
}
