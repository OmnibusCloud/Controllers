using System.Collections;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Tests.Mock;

/// <summary>
/// The variables of a job on an engine that gives a variable's own answer: a value the variable
/// refuses is reported as not set. The engine these tests are built with answers "set" whatever the
/// variable did, so an activity's check of the answer cannot be seen on it.
/// </summary>
internal sealed class RenderHonestVariables : IWitVariablesCollection
{
    #region Fields

    private readonly WitVariableCollection m_variables = new();

    #endregion

    #region Constructors

    public RenderHonestVariables(params IWitVariable[] variables)
    {
        foreach (var variable in variables)
            m_variables.Add(variable);
    }

    #endregion

    #region IWitVariablesCollection

    public bool TrySetValue<TValue>(string? key, TValue? value)
    {
        return m_variables.FirstOrDefault(variable => variable.Name == key)?.SetValue(value) ?? false;
    }

    public bool TrySetCollection<TValue>(string? key, IReadOnlyList<TValue> value)
    {
        return m_variables.FirstOrDefault(variable => variable.Name == key) is IWitCollection collection && collection.SetCollection(value);
    }

    public bool TryGetValue<TValue>(string? key, out TValue? value)
    {
        return m_variables.TryGetValue(key, out value);
    }

    public bool TryGetString(string? key, out string? value)
    {
        return m_variables.TryGetString(key, out value);
    }

    public bool TryGetObject(string? key, out object? value)
    {
        return m_variables.TryGetObject(key, out value);
    }

    public bool TryGetCollection<TValue>(string? key, out IReadOnlyList<TValue>? value)
    {
        return m_variables.TryGetCollection(key, out value);
    }

    public bool TryRemove(string? key)
    {
        return m_variables.TryRemove(key);
    }

    public IWitVariablesCollection Join(IEnumerable<IWitVariable> variables)
    {
        return new RenderHonestVariables(m_variables.Concat(variables).ToArray());
    }

    public IWitVariablesCollection Merge(IEnumerable<IWitVariable> variables)
    {
        m_variables.Merge(variables);
        return this;
    }

    public object Clone()
    {
        return new RenderHonestVariables(m_variables.Select(variable => (IWitVariable)variable.Clone()).ToArray());
    }

    public IWitVariable this[string key] => m_variables[key];

    public int Count => m_variables.Count;

    #endregion

    #region IEnumerable

    public IEnumerator<IWitVariable> GetEnumerator()
    {
        return m_variables.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    #endregion
}
