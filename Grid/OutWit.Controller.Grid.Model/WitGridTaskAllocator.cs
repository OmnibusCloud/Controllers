using System;
using System.Collections.Generic;
using System.Linq;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Grid.Model;

public static class WitGridTaskAllocator
{
    #region Constants

    private const string ERROR_NO_MACHINE_FOR_COPY = "A copy of an item has no machine left that does not already hold one.";

    private const string ERROR_NO_NODES = "There are no nodes to place the tasks on.";

    /// <summary>The rate of a node when neither its own nor anybody else's can be used: the engine's default.</summary>
    private const double DEFAULT_RATE = 1.0;

    /// <summary>The work of a task when no task of the call has an estimate: they count as equal.</summary>
    private const double DEFAULT_WORK = 1.0;

    private static readonly IReadOnlyDictionary<int, HashSet<Guid>> NO_HOLDERS = new Dictionary<int, HashSet<Guid>>();

    #endregion

    #region Functions

    /// <summary>
    /// Splits the tasks over the nodes: longest tasks first, each to the node that finishes it
    /// earliest by its planning rate, then nodes are left out, the slowest first, while the makespan
    /// stays within the threshold of the plan that uses them all. Tasks that are copies of one item
    /// land on different nodes.
    /// </summary>
    /// <remarks>
    /// <para>A node without a measured benchmark for the activity (a default row, zero iterations)
    /// ranks after every measured node and is planned with the slowest measured rate, never with
    /// the default of exactly 1.0: a machine nobody has timed must not outrank one that was
    /// measured slow. When nothing is measured, every node keeps its own rate. The engine's
    /// dispatch selector ranks unmeasured nodes last in the same way.</para>
    /// <para>A node whose benchmark says that it works on several tasks at once (<c>places</c>) is
    /// planned by its places: a task gets the speed of one place, not of the whole node, and waits only
    /// when all of them are taken. While nodes that are equally fast for a task have places free, the
    /// emptier one gets it. When no node says it, each counts as one worker with its whole rate.</para>
    /// <para>A node that works for other calls as well may come with a limit (<c>limit</c>): the most tasks
    /// this call may give it. It is kept as long as another node may take the task, even a much slower
    /// one; tasks nobody may take are dealt as if there were no limits.</para>
    /// <para>An estimate is taken as it is when it is a number from zero up. When no task of the call
    /// has any work to its name the tasks count as equal; one whose estimate is no number counts as
    /// the longest task that has one.</para>
    /// </remarks>
    /// <param name="nodes">Candidate nodes with their benchmark result for the activity.</param>
    /// <param name="tasks">The tasks to place.</param>
    /// <param name="improvementThresholdPct">How much makespan all the nodes that are left out may cost together (0.02 = 2%).</param>
    /// <returns>One group per node that received work.</returns>
    /// <exception cref="InvalidOperationException">An item has more copies than there are machines for them.</exception>
    public static IReadOnlyList<WitGridTaskGroup> Allocate(IReadOnlyList<IWitEngineActivityNode> nodes, IReadOnlyList<WitGridTask> tasks,
        double improvementThresholdPct = 0.02)
    {
        return Allocate(nodes, tasks, NO_HOLDERS, improvementThresholdPct);
    }

    /// <summary>
    /// Splits the tasks over the nodes like the plain overload, and also keeps each copy away from
    /// the machines that already hold a result for its item.
    /// </summary>
    /// <param name="nodes">Candidate nodes with their benchmark result for the activity.</param>
    /// <param name="tasks">The tasks to place.</param>
    /// <param name="holders">For each item, the machines that already returned a copy of it.</param>
    /// <param name="improvementThresholdPct">How much makespan all the nodes that are left out may cost together (0.02 = 2%).</param>
    /// <returns>One group per node that received work.</returns>
    /// <exception cref="InvalidOperationException">There are tasks and no nodes, or an item has more copies than there are machines for them.</exception>
    public static IReadOnlyList<WitGridTaskGroup> Allocate(IReadOnlyList<IWitEngineActivityNode> nodes, IReadOnlyList<WitGridTask> tasks,
        IReadOnlyDictionary<int, HashSet<Guid>> holders, double improvementThresholdPct = 0.02)
    {
        var candidates = Rank(nodes);

        if (candidates.Count == 0 && tasks.Count > 0)
            throw new InvalidOperationException(ERROR_NO_NODES);

        IReadOnlyList<int> places = WitGridPlaces.Of(candidates);
        IReadOnlyList<(WitGridTask Task, double Work)> planned = PlannedWork(tasks);

        // With copies every machine stays a candidate: a machine free of an item may be the slowest one.
        // So it does with places: the fastest place may be on the machine with the lowest rate in all.
        int maxNodesToUse = tasks.Any(task => task.ReplicaOf != null) || places.Any(number => number > 1)
            ? candidates.Count
            : Math.Min(candidates.Count, tasks.Count);

        IReadOnlyList<WitGridTaskGroup> optimalAllocation = Allocate(maxNodesToUse, candidates, places, planned, holders, improvementThresholdPct)
            ?? throw new InvalidOperationException(ERROR_NO_MACHINE_FOR_COPY);

        // Every smaller plan is held to the plan with all the nodes, not to the one taken before it:
        // otherwise each node left out may cost the threshold once more. A plan by places is held to
        // both times: few tasks would else be packed into the places of one machine for nothing.
        double longestMakespan = Makespan(optimalAllocation) * (1.0 + improvementThresholdPct);
        double longestOfNode = LongestOfNode(optimalAllocation) * (1.0 + improvementThresholdPct);

        for (int nodeCount = maxNodesToUse - 1; nodeCount >= 1; nodeCount--)
        {
            IReadOnlyList<WitGridTaskGroup>? currentAllocation = Allocate(nodeCount, candidates, places, planned, holders, improvementThresholdPct);
            if (currentAllocation == null || !(Makespan(currentAllocation) <= longestMakespan) || !(LongestOfNode(currentAllocation) <= longestOfNode))
                break;

            optimalAllocation = currentAllocation;
        }

        return optimalAllocation;
    }

    /// <summary>
    /// Orders the nodes for planning and fixes the rate each one is planned with.
    /// </summary>
    /// <remarks>
    /// A rate is what a node reports, and it is used only when it is a number. A node that reports an
    /// infinite rate, or none, counts as not measured and is planned with the slowest measured rate.
    /// A rate of zero is an answer: the benchmark could not run there. Such a node comes last and
    /// gets a task only when no other may take it.
    /// </remarks>
    /// <param name="nodes">Candidate nodes.</param>
    /// <returns>Measured nodes by rate, then unmeasured nodes by rate, each with its planning rate.</returns>
    public static IReadOnlyList<(IWitEngineActivityNode Node, double Rate)> Rank(IReadOnlyList<IWitEngineActivityNode> nodes)
    {
        var measured = nodes.Where(IsMeasured).OrderByDescending(node => node.BenchmarkResult.Rate).ToList();

        double? floor = measured.Count > 0 ? measured[^1].BenchmarkResult.Rate : null;

        var unmeasured = nodes.Where(node => !IsMeasured(node))
            .Select(node => (Node: node, Rate: double.IsFinite(node.BenchmarkResult.Rate) ? node.BenchmarkResult.Rate : floor ?? DEFAULT_RATE))
            .OrderByDescending(entry => entry.Rate)
            .Select(entry => (entry.Node, floor.HasValue ? Math.Min(entry.Rate, floor.Value) : entry.Rate));

        return measured.Select(node => (node, node.BenchmarkResult.Rate))
            .Concat(unmeasured)
            .ToList();
    }

    /// <summary>
    /// Orders the nodes for a call of one task: the one that would finish it first comes first.
    /// </summary>
    /// <remarks>
    /// A single task has one place of a node, however many others stand empty beside it. When no
    /// node says how many it has, the order is that of <see cref="Rank"/>.
    /// </remarks>
    /// <param name="nodes">Candidate nodes.</param>
    /// <returns>The nodes by the speed of one place; of equally fast ones, the one with the higher rate in all first.</returns>
    public static IReadOnlyList<IWitEngineActivityNode> RankForOneTask(IReadOnlyList<IWitEngineActivityNode> nodes)
    {
        var ranked = Rank(nodes);
        IReadOnlyList<int> places = WitGridPlaces.Of(ranked);

        return ranked
            .Select((entry, index) => (entry.Node, Rate: entry.Rate / places[index]))
            .OrderByDescending(entry => entry.Rate)
            .Select(entry => entry.Node)
            .ToList();
    }

    internal static bool IsMeasured(IWitEngineActivityNode node)
    {
        return node.BenchmarkResult.Iterations > 0
               && double.IsFinite(node.BenchmarkResult.Rate)
               && node.BenchmarkResult.Rate > 0;
    }

    /// <summary>The tasks, longest first, each with the work the plan counts for it.</summary>
    private static IReadOnlyList<(WitGridTask Task, double Work)> PlannedWork(IReadOnlyList<WitGridTask> tasks)
    {
        double longest = tasks.Where(task => double.IsFinite(task.Work)).Select(task => task.Work).DefaultIfEmpty(0).Max();

        return tasks
            .Select(task => (Task: task, Work: PlannedWork(task.Work, longest)))
            .OrderByDescending(entry => entry.Work)
            .ToList();
    }

    private static double PlannedWork(double work, double longest)
    {
        if (longest <= 0)
            return DEFAULT_WORK;

        return double.IsFinite(work) ? Math.Max(work, 0) : longest;
    }

    private static double Makespan(IReadOnlyList<WitGridTaskGroup> groups)
    {
        return groups.Select(group => group.Seconds).DefaultIfEmpty(0).Max();
    }

    private static double LongestOfNode(IReadOnlyList<WitGridTaskGroup> groups)
    {
        return groups.Select(group => group.SecondsOfNode).DefaultIfEmpty(0).Max();
    }

    /// <summary>Places the tasks on the first <paramref name="k"/> nodes; null when a copy has no machine there, or when these nodes may not take all the tasks and there are others.</summary>
    private static List<WitGridTaskGroup>? Allocate(int k, IReadOnlyList<(IWitEngineActivityNode Node, double Rate)> nodes, IReadOnlyList<int> places,
        IReadOnlyList<(WitGridTask Task, double Work)> tasks, IReadOnlyDictionary<int, HashSet<Guid>> holders, double tolerance)
    {
        IReadOnlyList<WitGridTaskGroup> groups
            = nodes.Take(k).Select((entry, index) => new WitGridTaskGroup(entry.Node, entry.Rate, places[index])).ToArray();

        bool bySpace = groups.Any(group => group.Places > 1);

        var placed = new Dictionary<int, HashSet<Guid>>();

        foreach (var (task, work) in tasks)
        {
            WitGridTaskGroup? bestGroup = FirstToFinish(groups, task, work, holders, placed, evenFull: false);

            // A limit is a wish of the host and not a reason to fail: a task too many waits on its node.
            if (bestGroup == null && k == nodes.Count)
                bestGroup = FirstToFinish(groups, task, work, holders, placed, evenFull: true);

            if (bestGroup == null)
                return null;

            // The rate is that of a full machine. How much faster a place is beside empty ones nobody
            // says, only that it is not slower: of machines as fast as each other the emptier one is taken.
            if (bySpace && bestGroup.HasFreePlace)
            {
                double latest = bestGroup.SecondsWith(work) * (1.0 + tolerance);

                foreach (var group in groups)
                {
                    if (!group.HasFreePlace || group.IsFull || group.FilledWithOneMore >= bestGroup.FilledWithOneMore || group.SecondsWith(work) > latest)
                        continue;

                    if (HoldsItem(group, task, holders) || HoldsItem(group, task, placed))
                        continue;

                    bestGroup = group;
                }
            }

            bestGroup.Add(task, work);

            if (task.ReplicaOf is int item)
            {
                if (!placed.TryGetValue(item, out var machines))
                    placed[item] = machines = new HashSet<Guid>();

                machines.Add(bestGroup.Node.NodeId);
            }
        }

        return groups.Where(group => group.Count > 0).ToList();
    }

    /// <summary>The group that would be done first with this task as well; of equal ones the first. Null when none may take it.</summary>
    private static WitGridTaskGroup? FirstToFinish(IReadOnlyList<WitGridTaskGroup> groups, WitGridTask task, double work,
        IReadOnlyDictionary<int, HashSet<Guid>> holders, IReadOnlyDictionary<int, HashSet<Guid>> placed, bool evenFull)
    {
        WitGridTaskGroup? best = null;
        double soonest = double.MaxValue;

        foreach (var group in groups)
        {
            if (group.IsFull && !evenFull || HoldsItem(group, task, holders) || HoldsItem(group, task, placed))
                continue;

            double completionTime = group.SecondsWith(work);

            if (best == null || completionTime < soonest)
            {
                soonest = completionTime;
                best = group;
            }
        }

        return best;
    }

    private static bool HoldsItem(WitGridTaskGroup group, WitGridTask task, IReadOnlyDictionary<int, HashSet<Guid>> holders)
    {
        return task.ReplicaOf is int item
               && holders.TryGetValue(item, out var machines)
               && machines.Contains(group.Node.NodeId);
    }

    #endregion
}
