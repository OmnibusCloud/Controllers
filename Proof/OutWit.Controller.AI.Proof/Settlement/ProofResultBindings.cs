using System.Runtime.CompilerServices;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// Which package every result was returned for, as the platform told the server. A result names the ticket of
/// the package it answers, and that is the node's word: a node that was given two packages may answer both
/// with the result of one. Grid (1.4.0 and later) knows which item each task was made of and tells the return
/// collection of a <c>Grid.ForEach</c> of every value it keeps (<c>OnGridAnswer</c> of
/// <see cref="Variables.WitVariableProofResultBatchCollection"/>); the collection hands the pair on to this
/// table, and the intake (<see cref="ProofIntake"/>) looks each result up when it reads its fan-out. A fan-out
/// of one copy is told of too.
/// <para>
/// What is remembered hangs on the result object, by its identity, and does not keep it alive. No member of a
/// type that travels carries it, so a node cannot say it of itself. A copy of a result is another object and
/// is not bound. A result told for two packages is bound to neither: it answers at most one, and nobody can
/// say which. Grid may call from several threads; nothing here throws for what it is given, since an exception
/// would only leave the result unbound.
/// </para>
/// </summary>
internal static class ProofResultBindings
{
    #region Constants

    /// <summary>What a result told for two packages is remembered under: no ticket a package has.</summary>
    private const string TOLD_TWICE = "";

    private static readonly ConditionalWeakTable<ProofResultBatchData, string> TICKETS = new();

    #endregion

    #region Functions

    /// <summary>
    /// Remembers that a result was returned for a task of a package. Anything else (no item, no value, an item
    /// that is no package, a value that is no result) is not remembered.
    /// </summary>
    /// <param name="item">The item of the call's collection the task was made of.</param>
    /// <param name="value">The value the node returned for it, as it joins the results.</param>
    public static void Bind(object? item, object? value)
    {
        if (item is not ProofBatchData package || value is not ProofResultBatchData result)
            return;

        var ticket = package.Ticket ?? TOLD_TWICE;
        if (TICKETS.TryAdd(result, ticket))
            return;

        if (!TICKETS.TryGetValue(result, out var known) || !string.Equals(known, ticket, StringComparison.Ordinal))
            TICKETS.AddOrUpdate(result, TOLD_TWICE);
    }

    /// <summary>The ticket of the package a result was returned for, as the platform told it.</summary>
    /// <param name="result">The result, the object the collection holds.</param>
    /// <returns>The ticket; empty for a result told for two packages; null for one nothing was told of.</returns>
    public static string? TicketOf(ProofResultBatchData result)
    {
        return TICKETS.TryGetValue(result, out var ticket) ? ticket : null;
    }

    #endregion
}
