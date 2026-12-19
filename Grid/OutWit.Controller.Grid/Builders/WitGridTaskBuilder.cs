using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OutWit.Controller.Grid.Model;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Grid.Builders;

internal static class WitGridTaskBuilder
{
    #region Constants

    /// <summary>
    /// The prefix of a return slot's name. A task's slot is this prefix and a number, and it is the
    /// return reference of the task's own activity: that reference, not the prefix, says what a task
    /// asks its node for.
    /// </summary>
    internal const string RETURN_VARIABLE_NAME = "return";

    /// <summary>
    /// What stands between an item's name and the number of one of its elements, when the item is a list.
    /// </summary>
    private const string ELEMENT_SUFFIX = ".Item";

    #endregion

    /// <summary>
    /// Builds the tasks of a call: one task an item, with its own return slot when the transformer
    /// returns a value.
    /// </summary>
    /// <param name="me">The controller manager that estimates the work.</param>
    /// <param name="collection">The items of the call.</param>
    /// <param name="activity">The transformer activity.</param>
    /// <param name="pool">The outer variables.</param>
    /// <param name="iterationVariableName">The name of the iteration variable.</param>
    /// <param name="slotItems">Where the item of every return slot is written, by slot name, for a return collection that asked to be told; null when nobody asked. It stays on the host: nothing of it goes into a task.</param>
    /// <returns>One task per item, longest first.</returns>
    public static IReadOnlyList<WitGridTask> BuildTasks(this IWitControllerManager me, IEnumerable collection, IWitActivity activity, IWitVariablesCollection pool, string iterationVariableName, IDictionary<string, object?>? slotItems = null)
    {
        var tasks = new List<WitGridTask>();

        int index = 0;
        foreach (var value in collection)
            tasks.Add(me.BuildIterationTask(value, null, ref index, activity, pool, iterationVariableName, slotItems));

        return tasks.OrderByDescending(task => task.Work).ToList();
    }

    /// <summary>
    /// Builds the tasks of a call where some items run more than once. Return slots are numbered
    /// along the shuffled <paramref name="slots"/>, so a slot's number says nothing about the item.
    /// </summary>
    /// <param name="me">The controller manager that estimates the work.</param>
    /// <param name="items">The items of the call.</param>
    /// <param name="slots">The item index of every execution, from <see cref="WitGridReplicaPlanner"/>.</param>
    /// <param name="activity">The transformer activity.</param>
    /// <param name="pool">The outer variables.</param>
    /// <param name="iterationVariableName">The name of the iteration variable.</param>
    /// <param name="slotItems">Where the item of every return slot is written, by slot name, for a return collection that asked to be told; null when nobody asked. Every copy of an item has its own slot and the same item. It stays on the host: nothing of it goes into a task.</param>
    /// <returns>One task per execution, longest first.</returns>
    public static IReadOnlyList<WitGridTask> BuildTasks(this IWitControllerManager me, IReadOnlyList<object> items, IReadOnlyList<int> slots, IWitActivity activity, IWitVariablesCollection pool, string iterationVariableName, IDictionary<string, object?>? slotItems = null)
    {
        var executions = slots.GroupBy(slot => slot).ToDictionary(group => group.Key, group => group.Count());

        var tasks = new List<WitGridTask>(slots.Count);

        int index = 0;
        foreach (int slot in slots)
            tasks.Add(me.BuildIterationTask(items[slot], executions[slot] > 1 ? slot : null, ref index, activity, pool, iterationVariableName, slotItems));

        return tasks.OrderByDescending(task => task.Work).ToList();
    }

    private static WitGridTask BuildIterationTask(this IWitControllerManager me, object value, int? replicaOf, ref int index, IWitActivity activity, IWitVariablesCollection pool, string iterationVariableName, IDictionary<string, object?>? slotItems)
    {
        string? returnVariableName = null;
        var taskActivity = (IWitActivity)activity.Clone();

        if (taskActivity is IWitFunction function)
        {
            returnVariableName = $"{RETURN_VARIABLE_NAME}{index++}";
            function.SetReturnReference(returnVariableName);

            // The slot is numbered once a call, so its name stands for this task's item alone.
            if (slotItems != null)
                slotItems[returnVariableName] = value;
        }

        var variables = BuildVariables(pool, iterationVariableName, returnVariableName, value, taskActivity);
        var work = me.EstimateWork(taskActivity, variables);

        return new WitGridTask
        {
            Work = work,
            ReplicaOf = replicaOf,
            Variables = variables,
            Activity = taskActivity
        };
    }

    /// <summary>
    /// Builds a SINGLE task from <paramref name="activity"/> for one-node delegation
    /// (Grid.Delegate). Unlike <see cref="BuildTasks"/> there is no iteration variable:
    /// the activity's arguments reference the pool directly. The same reference-scoped
    /// pool filter applies — only variables the activity actually consumes are forwarded
    /// to the node, plus a return slot if the activity is a function.
    /// </summary>
    public static WitGridTask BuildTask(this IWitControllerManager me, IWitActivity activity, IWitVariablesCollection pool)
    {
        string? returnVariableName = null;
        var taskActivity = (IWitActivity)activity.Clone();

        if (taskActivity is IWitFunction function)
        {
            returnVariableName = $"{RETURN_VARIABLE_NAME}0";
            function.SetReturnReference(returnVariableName);
        }

        var variables = BuildSingleTaskVariables(pool, returnVariableName, taskActivity);
        var work = me.EstimateWork(taskActivity, variables);

        return new WitGridTask
        {
            Work = work,
            Variables = variables,
            Activity = taskActivity
        };
    }

    private static IWitVariablesCollection BuildSingleTaskVariables(IWitVariablesCollection pool, string? returnVariableName, IWitActivity transformerActivity)
    {
        var variables = new WitVariableCollection();
        if (!string.IsNullOrEmpty(returnVariableName))
            variables.Add(new WitVariableObject(returnVariableName));

        // Same scope filter as BuildVariables, minus the iteration variable: forward
        // only the outer-pool variables the delegated activity actually references.
        var referenced = CollectReferences(transformerActivity);
        var filteredPool = pool.Where(variable => referenced.Contains(variable.Name));
        return variables.Join(filteredPool);
    }

    private static IWitVariablesCollection BuildVariables(IWitVariablesCollection pool, string iterationVariableName, string? returnVariableName, object value, IWitActivity transformerActivity)
    {
        var variables = new WitVariableCollection();
        if(!string.IsNullOrEmpty(returnVariableName))
            variables.Add(new WitVariableObject(returnVariableName));

        // Only what the transformer actually references goes to the node - anything else is unused
        // there and would waste serialised payload bytes per task. Distributed ForEach over thousands
        // of iterations would otherwise multiply the outer-scope cost by the iteration count, and an
        // item that is a list would send all its elements for the one the transformer uses.
        var referenced = CollectReferences(transformerActivity);

        if (value is string || value is not IEnumerable collection)
            variables.Add(new WitVariableObject(iterationVariableName, value));
        else
            AddListItem(variables, iterationVariableName, collection, referenced);

        // What was added above (return slot, item) hides a variable of the script with the same name.
        return variables.Join(pool.Where(variable => referenced.Contains(variable.Name)));
    }

    /// <summary>
    /// Adds what the transformer names of an item that is a list: the item itself under its own name,
    /// and its elements under <c>name.Item1</c>, <c>name.Item2</c>, ...
    /// </summary>
    private static void AddListItem(WitVariableCollection variables, string name, IEnumerable item, HashSet<string> referenced)
    {
        if (referenced.Contains(name))
            variables.Add(new WitVariableObject(name, item));

        string prefix = name + ELEMENT_SUFFIX;
        int left = referenced.Count(reference => reference.StartsWith(prefix, System.StringComparison.Ordinal));
        if (left == 0)
            return;

        int number = 1;
        foreach (object? element in item)
        {
            string elementName = $"{prefix}{number++}";
            if (!referenced.Contains(elementName))
                continue;

            variables.Add(new WitVariableObject(elementName, element));

            if (--left == 0)
                return;
        }
    }

    /// <summary>
    /// Walks <paramref name="activity"/>'s declared properties (recursively
    /// through nested IWitParameter / IWitArray / IWitActivity values) and
    /// collects every <see cref="IWitReference.Reference"/> name. Lets
    /// <see cref="BuildVariables"/> ship only the outer-pool variables the
    /// transformer actually consumes to remote nodes.
    /// </summary>
    private static HashSet<string> CollectReferences(IWitActivity activity)
    {
        var refs = new HashSet<string>(System.StringComparer.Ordinal);
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        Walk(activity, refs, visited);
        return refs;
    }

    private static void Walk(object? node, HashSet<string> refs, HashSet<object> visited)
    {
        if (node is null) return;
        if (!visited.Add(node)) return;

        switch (node)
        {
            case IWitReference reference when !string.IsNullOrEmpty(reference.Reference):
                refs.Add(reference.Reference!);
                return;
            case IWitConstant:
                return;
        }

        // IWitArray exposes nested parameters via IReadOnlyList<IWitParameter>.
        if (node is IEnumerable<IWitParameter> seq)
        {
            foreach (var item in seq)
                Walk(item, refs, visited);
            // Fall through to also inspect properties on the collection
            // itself (some types are both a sequence and carry extra state).
        }

        // Reflect over properties whose declared type can transport a reference:
        // anything assignable to IWitParameter, IWitActivity, or a sequence of
        // either. Skip primitives, strings, indexers, and write-only props.
        foreach (var prop in node.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0) continue;
            if (prop.GetMethod is null) continue;

            var propType = prop.PropertyType;
            if (!CanCarryReferences(propType)) continue;

            object? value;
            try { value = prop.GetValue(node); }
            catch { continue; }

            Walk(value, refs, visited);
        }
    }

    private static bool CanCarryReferences(System.Type type)
    {
        if (typeof(IWitParameter).IsAssignableFrom(type)) return true;
        if (typeof(IWitActivity).IsAssignableFrom(type)) return true;
        if (typeof(IEnumerable<IWitParameter>).IsAssignableFrom(type)) return true;
        if (typeof(IEnumerable<IWitActivity>).IsAssignableFrom(type)) return true;
        return false;
    }
}
