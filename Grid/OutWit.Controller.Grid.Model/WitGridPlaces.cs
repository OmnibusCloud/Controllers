using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Grid.Model;

/// <summary>
/// How many tasks of an activity each node works on at once. A node says it in its benchmark result,
/// under <see cref="KEY"/>; its rate is that of the whole node with all of them at work.
/// </summary>
internal static class WitGridPlaces
{
    #region Constants

    /// <summary>The entry of the benchmark result's own values that holds the number.</summary>
    internal const string KEY = "places";

    /// <summary>The entry that holds the most tasks a call may give to the node.</summary>
    internal const string KEY_LIMIT = "limit";

    /// <summary>What a quotient may be above a whole number before it counts as the next one.</summary>
    private const double ROUNDING = 1e-9;

    #endregion

    #region Functions

    /// <summary>
    /// The places every node is planned with.
    /// </summary>
    /// <remarks>
    /// When no node says a number, each has one place: the node is one worker with the rate of the
    /// whole. When some do, a node that says none is taken for one with places as slow as the slowest
    /// known, so that a node never comes first for not having said it.
    /// </remarks>
    /// <param name="nodes">The nodes, each with its planning rate.</param>
    /// <returns>The number of places of each node, in the order of the nodes.</returns>
    internal static IReadOnlyList<int> Of(IReadOnlyList<(IWitEngineActivityNode Node, double Rate)> nodes)
    {
        int?[] said = nodes.Select(entry => SaidBy(entry.Node)).ToArray();

        double slowest = nodes
            .Select((entry, index) => said[index] is int places ? entry.Rate / places : double.PositiveInfinity)
            .DefaultIfEmpty(double.PositiveInfinity)
            .Min();

        return nodes
            .Select((entry, index) => said[index] ?? Reckoned(entry.Rate, slowest))
            .ToArray();
    }

    /// <summary>
    /// The most tasks a call may give to a node. The host says it when the node has work of other
    /// calls, measured or not: its other places are not this call's.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The number; <see cref="int.MaxValue"/> when nothing is said that can be used.</returns>
    internal static int LimitOf(IWitEngineActivityNode node)
    {
        return Number(node, KEY_LIMIT) ?? int.MaxValue;
    }

    /// <summary>
    /// The number a node says, or null when it says none that can be used. A node whose benchmark
    /// did not run says nothing.
    /// </summary>
    private static int? SaidBy(IWitEngineActivityNode node)
    {
        return WitGridTaskAllocator.IsMeasured(node) ? Number(node, KEY) : null;
    }

    private static int? Number(IWitEngineActivityNode node, string key)
    {
        if (node.BenchmarkResult.Custom?.TryGetValue(key, out string? text) != true)
            return null;

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number > 0
            ? number
            : null;
    }

    private static int Reckoned(double rate, double slowest)
    {
        return (int)Math.Clamp(Math.Ceiling(rate / slowest - ROUNDING), 1, int.MaxValue);
    }

    #endregion
}
