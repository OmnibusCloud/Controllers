using System.Globalization;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The fixed sentences the documents carry: what a reader of a certificate must know (each when it
/// applies), what the stages trust, the warning and the note on artifacts beside a reader's own
/// re-check, the sentence of a <c>check</c> report on what a confirmation judges, the sentence on
/// trusted machines of the capabilities document, and the sentence a message is replaced with when
/// it still names a path of a machine. A document never carries a sentence that is not here.
/// </summary>
public static class ProofSentences
{
    #region Constants

    /// <summary>Always: the project's source is declared, never checked.</summary>
    public const string DECLARED = "The project's URL, commit and sources are declared by the submitter and were not checked: we never build a project.";

    /// <summary>
    /// A module of the challenge defines notation of its own (<c>notation</c>, <c>notation3</c>): its statements, which
    /// the certificate prints, read as that notation says. Directly behind <see cref="DECLARED"/>.
    /// </summary>
    public const string NOTATION = "The challenge defines notation of its own: read its statements with it.";

    /// <summary>
    /// <c>one_kernel</c>: only Lean's kernel accepted; the place holds why the second kernel did not
    /// (its execution, <c>disputed</c>, or <c>unavailable</c> when it never ran).
    /// </summary>
    public const string ONE_KERNEL = "Only Lean's kernel accepted the closure: the second kernel did not complete ({0}).";

    /// <summary>
    /// A verification no machine of the group could hold under its memory cap: every copy ended with the node's fault
    /// <c>memory_insufficient</c>. The places hold the verification's word and its cap in GiB, to one decimal.
    /// </summary>
    public const string UNHELD = "No machine of the group could hold {0} under its memory cap of {1} GiB: it did not run.";

    /// <summary>
    /// A verification whose packages carried no cap, that no machine of the group had the memory for: every copy ended
    /// with the node's fault <c>memory_insufficient</c>. The places hold the memory it needs in GiB, to one decimal, and
    /// the verification's word.
    /// </summary>
    public const string UNHELD_NEED = "No machine of the group had the {0} GiB of memory {1} needs: it did not run.";

    /// <summary><c>copies_short</c>.</summary>
    public const string COPIES_SHORT = "A verification rests on one machine.";

    /// <summary><c>unbound</c>.</summary>
    public const string UNBOUND = "The platform did not say which package each result came back for: no answer counts as a second machine.";

    /// <summary><c>fast_only</c>.</summary>
    public const string FAST_ONLY = "Only the compiled form's fast stage ran: no kernel replayed the closure from the axioms.";

    /// <summary>The proof uses native-evaluation axioms.</summary>
    public const string NATIVE = "The proof uses native-evaluation axioms: it trusts Lean's compiler for those steps, which no kernel checked.";

    /// <summary>The alarm <c>kernels_disagree</c>.</summary>
    public const string KERNELS_DISAGREE = "Two kernels disagree on an export that passed the pre-check: a kernel bug, or an input the pre-check should refuse.";

    /// <summary><c>fast_incomplete</c>.</summary>
    public const string FAST_INCOMPLETE = "The full stage accepted the closure; the requested fast stage did not complete.";

    /// <summary>The alarm <c>stages_disagree</c>, the fast stage's rejection beside an accepted full stage.</summary>
    public const string STAGES_DISAGREE = "The fast stage rejected what the full stage accepted: the outcome is undetermined, and both stages are kept as they settled.";

    /// <summary>The alarm <c>stages_disagree</c> the other way round: the fast stage's acceptance beside the full stage's rejection, which stands.</summary>
    public const string STAGES_DISAGREE_REJECTED = "The fast stage accepted what the full stage rejected: the full stage's rejection is the outcome, and both stages are kept as they settled.";

    /// <summary>Always in a <c>check</c> report: what a confirmation judges (<c>confirmation.scope: artifact</c>).</summary>
    public const string CONFIRMATION_SCOPE = "A confirmation judged the returned export against the challenge's export on two machines, at least one of them another than the one that checked the item; it did not elaborate the submitted text again, so it does not show that the export was made from that text.";

    /// <summary>In a <c>check</c> report with an accepted row that rests on a native evaluation.</summary>
    public const string NATIVE_ROWS = "An accepted row that rests on a native evaluation is never verified: it trusts Lean's compiler for those steps, which no kernel checks, so no machine was asked to confirm it.";

    /// <summary>What the full stage trusts.</summary>
    public const string FULL_TRUSTED = "The kernels named; comparator's statement check and plumbing; the challenge's text and its elaboration in Mathlib's official build of the revision, pinned by the profile; Lean's exporter. Not the submitter's build or files.";

    /// <summary>What the fast stage trusts; the places hold the revision and the profile's id.</summary>
    public const string FAST_TRUSTED = "Mathlib's official build of {0}, pinned by profile {1}; the structure of the submitted files; Lean's kernel.";

    /// <summary>Beside a reader's re-check: what the digests promise.</summary>
    public const string RECHECK_ARTIFACTS = "The digests identify the export and the challenge export; they do not promise that either can still be fetched. Get them from their publisher and check them against these digests.";

    /// <summary>Beside a reader's re-check: what the commands run.</summary>
    public const string RECHECK_WARNING = "These commands run Lean on files you did not make: they elaborate the challenge's text and parse a stranger's export. On Windows and macOS they run with no sandbox (`--inadvisably-no-sandbox`); on Linux Lake's own sandbox wraps only the kernels, parses outside it, and leaves the host's sockets under `/run` reachable. Run them in a virtual machine or a container you can lose.";

    /// <summary>The capabilities document: where the controller runs.</summary>
    public const string TRUSTED_MACHINES = "Proof is off by default. It runs only on machines whose platform admin or own user accepted it, and runs there the code it is given: a candidate, a challenge, compiled files. Accept it only on machines you would let run your team's Lean code.";

    /// <summary>A message that still names a path of a machine, written in its place.</summary>
    public const string MESSAGE_WITHHELD = "The message was withheld: it named a path of the machine that ran it.";

    #endregion

    #region Functions

    /// <summary>The sentence of <c>one_kernel</c> with the reason the second kernel did not accept.</summary>
    /// <param name="reason">Its execution, <c>disputed</c>, or <c>unavailable</c>.</param>
    /// <returns>The sentence.</returns>
    public static string OneKernel(string reason)
    {
        return string.Format(CultureInfo.InvariantCulture, ONE_KERNEL, reason);
    }

    /// <summary>The sentence of a verification no machine of the group could hold.</summary>
    /// <param name="verification">The verification's word.</param>
    /// <param name="bytes">Its memory cap, in bytes.</param>
    /// <returns>The sentence, the cap in GiB to one decimal.</returns>
    public static string Unheld(string verification, long bytes)
    {
        return string.Format(CultureInfo.InvariantCulture, UNHELD, verification, Gib(bytes));
    }

    /// <summary>The sentence of a verification without a cap that no machine of the group had the memory for.</summary>
    /// <param name="verification">The verification's word.</param>
    /// <param name="bytes">The memory it needs, in bytes.</param>
    /// <returns>The sentence, the memory in GiB to one decimal.</returns>
    public static string UnheldNeed(string verification, long bytes)
    {
        return string.Format(CultureInfo.InvariantCulture, UNHELD_NEED, Gib(bytes), verification);
    }

    /// <summary>The sentence of what the fast stage trusts.</summary>
    /// <param name="revision">The Mathlib revision.</param>
    /// <param name="profile">The profile's id.</param>
    /// <returns>The sentence.</returns>
    public static string FastTrusted(string revision, string profile)
    {
        return string.Format(CultureInfo.InvariantCulture, FAST_TRUSTED, revision, profile);
    }

    #endregion

    #region Tools

    /// <summary>Bytes in GiB, to one decimal.</summary>
    private static string Gib(long bytes)
    {
        return (bytes / (double)(1L << 30)).ToString("F1", CultureInfo.InvariantCulture);
    }

    #endregion
}
