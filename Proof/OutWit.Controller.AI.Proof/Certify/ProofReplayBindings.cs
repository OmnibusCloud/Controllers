using System.Runtime.CompilerServices;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// Which package every result of a <c>replay</c> was returned for, as the platform told the server: the same table as a
/// <c>check</c> run keeps (<see cref="Settlement.ProofResultBindings"/>), for the packages and the results of a replay's
/// steps. A result names the ticket of the package it answers, and that is the node's word; Grid (1.4.0 and later)
/// tells the return collection of every value it keeps with the item of the call's collection its task was made of, and
/// the collection hands the pair on to this table.
/// <para>
/// What is remembered hangs on the result object, by its identity, and does not keep it alive. No member of a type
/// that travels carries it, so a node cannot say it of itself. A result told for two packages is bound to neither.
/// Nothing here throws for what it is given.
/// </para>
/// </summary>
internal static class ProofReplayBindings
{
    #region Constants

    /// <summary>What a result told for two packages is remembered under: no ticket a package has.</summary>
    private const string TOLD_TWICE = "";

    private static readonly ConditionalWeakTable<object, string> TICKETS = new();

    #endregion

    #region Functions

    /// <summary>
    /// Remembers that a result was returned for a task of a package. Anything else (no item, no value, an item that is
    /// no package of a replay, a value that is no result of one) is not remembered.
    /// </summary>
    /// <param name="item">The item of the call's collection the task was made of.</param>
    /// <param name="value">The value the node returned for it, as it joins the results.</param>
    public static void Bind(object? item, object? value)
    {
        if (TicketOfPackage(item) is not { } ticket || !IsResult(value))
            return;

        if (TICKETS.TryAdd(value!, ticket))
            return;

        if (!TICKETS.TryGetValue(value!, out var known) || !string.Equals(known, ticket, StringComparison.Ordinal))
            TICKETS.AddOrUpdate(value!, TOLD_TWICE);
    }

    /// <summary>The ticket of the package a result was returned for, as the platform told it.</summary>
    /// <param name="result">The result, the object the collection holds.</param>
    /// <returns>The ticket; empty for a result told for two packages; null for one nothing was told of.</returns>
    public static string? TicketOf(object result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return TICKETS.TryGetValue(result, out var ticket) ? ticket : null;
    }

    /// <summary>The ticket a package of a replay's step names; null for anything else.</summary>
    /// <param name="item">The package.</param>
    /// <returns>The ticket.</returns>
    public static string? TicketOfPackage(object? item)
    {
        return item switch
        {
            ProofProfileRequestData request => request.Ticket ?? TOLD_TWICE,
            ProofChallengePackageData challenge => challenge.Ticket ?? TOLD_TWICE,
            ProofCompiledPackageData compiled => compiled.Ticket ?? TOLD_TWICE,
            ProofVerificationPackageData verification => verification.Ticket ?? TOLD_TWICE,
            _ => null
        };
    }

    /// <summary>Whether a value is a result of a replay's step.</summary>
    /// <param name="value">The value.</param>
    /// <returns>True for a result.</returns>
    public static bool IsResult(object? value)
    {
        return value is ProofProfileMadeData or ProofChallengeExportData or ProofCompiledExportData or ProofReplayModulesData or ProofVerificationResultData;
    }

    #endregion
}
