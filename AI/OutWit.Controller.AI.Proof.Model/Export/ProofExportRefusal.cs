namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The refusal of one run of the pre-check: the first rule the export broke. Whatever reads the
/// export reports a broken rule here and returns false to its caller; nothing is thrown for
/// what an export holds. Only the first report is kept.
/// </summary>
internal sealed class ProofExportRefusal
{
    #region Functions

    /// <summary>
    /// Reports a broken rule.
    /// </summary>
    /// <param name="code">The rule's code (<see cref="ProofExportCodes"/>).</param>
    /// <param name="reason">What is wrong, in a sentence.</param>
    /// <returns>Always false, so that a reader can return the report as its own result.</returns>
    public bool Set(string code, string reason)
    {
        if (Code != null)
            return false;

        Code = code;
        Reason = reason;
        return false;
    }

    #endregion

    #region Properties

    /// <summary>The code of the first broken rule; null while no rule is broken.</summary>
    public string? Code { get; private set; }

    /// <summary>What is wrong, in a sentence; empty while no rule is broken.</summary>
    public string Reason { get; private set; } = "";

    #endregion
}
