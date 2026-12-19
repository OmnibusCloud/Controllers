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

    private double m_plannedWork;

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
    {
        Node = node;
        Rate = Math.Max(rate, ModelBase.DEFAULT_TOLERANCE);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Gives the node one more task.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <param name="work">The work the plan counts for it: the task's own estimate, or what stands for it when it has none.</param>
    internal void Add(WitGridTask task, double work)
    {
        m_tasks.Add(task);
        TotalWork += task.Work;
        m_plannedWork += work;
    }

    /// <summary>
    /// How long the node would take with one more task.
    /// </summary>
    /// <param name="work">The work the plan counts for the task.</param>
    /// <returns>The time in seconds.</returns>
    internal double SecondsWith(double work)
    {
        return (m_plannedWork + work) / Rate;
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

    public double Rate { get; }

    /// <summary>
    /// The same in seconds. Plans are compared by it and not by <see cref="Eta"/>, which counts in
    /// ticks of 100 ns and ends after 29,000 years: a call of very little work would last no time at
    /// all whatever its plan, and one of very much could not be planned.
    /// </summary>
    internal double Seconds => m_plannedWork / Rate;

    #endregion
}
