using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OutWit.Common.Abstract;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Grid.Model;

public class WitGridTaskGroup : IEnumerable<WitGridTask>
{
    #region Fields

    private readonly List<WitGridTask> m_tasks = new ();

    /// <summary>The work planned for each place that has some; null when the node has one place.</summary>
    private readonly PriorityQueue<double, double>? m_loads;

    private double m_plannedWork;

    /// <summary>The work before the place that is free first: a new task starts after it.</summary>
    private double m_shortestLoad;

    private double m_longestLoad;

    #endregion

    #region Constructors

    public WitGridTaskGroup(IWitEngineActivityNode node)
        : this(node, node.BenchmarkResult.Rate)
    {
    }

    /// <summary>
    /// A group whose planning rate differs from the node's own benchmark rate: the allocator
    /// hands an unmeasured node the slowest measured rate, so an unknown machine is never
    /// assumed to be the fastest one.
    /// </summary>
    /// <param name="node">The node the group is planned for.</param>
    /// <param name="rate">The rate the plan assumes for it (work units per second).</param>
    public WitGridTaskGroup(IWitEngineActivityNode node, double rate)
        : this(node, rate, 1)
    {
    }

    /// <summary>
    /// A group on a node that works on several tasks at once. Each of its places has an equal part
    /// of the rate, so a single task takes as long as one place needs for it.
    /// </summary>
    /// <param name="node">The node the group is planned for.</param>
    /// <param name="rate">The rate the plan assumes for the whole node, with all places at work.</param>
    /// <param name="places">How many tasks the node works on at once.</param>
    /// <exception cref="ArgumentOutOfRangeException">The number of places is below one.</exception>
    public WitGridTaskGroup(IWitEngineActivityNode node, double rate, int places)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(places, 1);

        Node = node;
        Rate = Math.Max(rate, ModelBase.DEFAULT_TOLERANCE);
        Places = places;
        Limit = WitGridPlaces.LimitOf(node);

        if (places > 1)
            m_loads = new PriorityQueue<double, double>();
    }

    #endregion

    #region Functions

    /// <summary>
    /// Gives the node one more task: to a place without work, or to the one that is free first.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <param name="work">The work the plan counts for it: the task's own estimate, or what stands for it when it has none.</param>
    internal void Add(WitGridTask task, double work)
    {
        m_tasks.Add(task);
        TotalWork += task.Work;
        m_plannedWork += work;

        double load = m_shortestLoad + work;
        m_longestLoad = Math.Max(m_longestLoad, load);
        m_shortestLoad = Taken(load);
    }

    /// <summary>
    /// Puts the load back on its place.
    /// </summary>
    /// <param name="load">What the place has to do now.</param>
    /// <returns>The work before the place that is free first after that.</returns>
    private double Taken(double load)
    {
        if (m_loads == null)
            return load;

        if (m_loads.Count == Places)
            m_loads.Dequeue();

        m_loads.Enqueue(load, load);

        return m_loads.Count < Places ? 0 : m_loads.Peek();
    }

    /// <summary>
    /// When the node would be done with one more task.
    /// </summary>
    /// <param name="work">The work the plan counts for the task.</param>
    /// <returns>The time in seconds.</returns>
    internal double SecondsWith(double work)
    {
        return (m_shortestLoad + work) / PlaceRate;
    }

    private static TimeSpan ToTime(double seconds)
    {
        return seconds < TimeSpan.MaxValue.TotalSeconds ? TimeSpan.FromSeconds(seconds) : TimeSpan.MaxValue;
    }

    #endregion

    #region IEnumerable

    public IEnumerator<WitGridTask> GetEnumerator()
    {
        return m_tasks.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    #endregion

    #region Properties

    public IWitEngineActivityNode Node { get; }
    
    public double TotalWork { get; private set; }

    /// <summary>
    /// How long the plan thinks the node will take; the longest time there is when the plan thinks
    /// of more.
    /// </summary>
    public TimeSpan Eta => ToTime(Seconds);
    
    public int Count => m_tasks.Count;

    /// <summary>The rate the plan assumes for the whole node, with all its places at work.</summary>
    public double Rate { get; }

    /// <summary>How many tasks the node works on at once.</summary>
    public int Places { get; }

    /// <summary>How full the node would be with one more task: 1 when that takes the last place.</summary>
    internal double FilledWithOneMore => (Count + 1.0) / Places;

    internal bool HasFreePlace => Count < Places;

    /// <summary>Whether the call may give the node no more tasks (<see cref="WitGridPlaces.LimitOf"/>).</summary>
    internal bool IsFull => Count >= Limit;

    private int Limit { get; }

    /// <summary>
    /// The same in seconds. Plans are compared by it and not by <see cref="Eta"/>, which counts in
    /// ticks of 100 ns and ends after 29,000 years: a call of very little work would last no time at
    /// all whatever its plan, and one of very much could not be planned.
    /// </summary>
    internal double Seconds => m_longestLoad / PlaceRate;

    /// <summary>
    /// How long the work of the group is for the node as a whole, in seconds. With one place it is
    /// <see cref="Seconds"/>; with more it says how much of the node the group takes.
    /// </summary>
    internal double SecondsOfNode => m_plannedWork / Rate;

    private double PlaceRate => Rate / Places;

    #endregion
}
