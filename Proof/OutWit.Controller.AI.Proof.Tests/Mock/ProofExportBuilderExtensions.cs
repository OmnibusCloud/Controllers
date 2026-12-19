namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The declarations a test export may hold, each written as the exporter writes it: an axiom, a
/// definition, a theorem, an opaque constant, a constant of the quotient, an inductive block.
/// </summary>
internal static class ProofExportBuilderExtensions
{
    #region Declarations

    /// <summary>An axiom.</summary>
    /// <param name="export">The export.</param>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="levelParams">Its level parameters.</param>
    /// <returns>The place of its line in <see cref="ProofExportBuilder.Lines"/>.</returns>
    public static int Axiom(this ProofExportBuilder export, long name, long type, params long[] levelParams)
    {
        return export.Declare($"{{\"axiom\":{{\"isUnsafe\":false,\"levelParams\":[{string.Join(",", levelParams)}],\"name\":{name},\"type\":{type}}}}}", 1);
    }

    /// <summary>A definition.</summary>
    /// <param name="export">The export.</param>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="value">Its value.</param>
    /// <param name="hints">Its reducibility hints, as JSON.</param>
    /// <param name="safety">Its safety word.</param>
    /// <returns>The place of its line in <see cref="ProofExportBuilder.Lines"/>.</returns>
    public static int Definition(this ProofExportBuilder export, long name, long type, long value, string hints = "{\"regular\":1}", string safety = "safe")
    {
        return export.Declare($"{{\"def\":{{\"all\":[{name}],\"hints\":{hints},\"levelParams\":[],\"name\":{name},\"safety\":\"{safety}\",\"type\":{type},\"value\":{value}}}}}", 1);
    }

    /// <summary>A theorem.</summary>
    /// <param name="export">The export.</param>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The place of its line in <see cref="ProofExportBuilder.Lines"/>.</returns>
    public static int Theorem(this ProofExportBuilder export, long name, long type, long value)
    {
        return export.Declare($"{{\"thm\":{{\"all\":[{name}],\"levelParams\":[],\"name\":{name},\"type\":{type},\"value\":{value}}}}}", 1, 1);
    }

    /// <summary>An opaque constant.</summary>
    /// <param name="export">The export.</param>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The place of its line in <see cref="ProofExportBuilder.Lines"/>.</returns>
    public static int Opaque(this ProofExportBuilder export, long name, long type, long value)
    {
        return export.Declare($"{{\"opaque\":{{\"all\":[{name}],\"isUnsafe\":false,\"levelParams\":[],\"name\":{name},\"type\":{type},\"value\":{value}}}}}", 1);
    }

    /// <summary>A constant of the quotient.</summary>
    /// <param name="export">The export.</param>
    /// <param name="kind">Its kind word.</param>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="levelParams">Its level parameters.</param>
    /// <returns>The place of its line in <see cref="ProofExportBuilder.Lines"/>.</returns>
    public static int Quot(this ProofExportBuilder export, string kind, long name, long type, params long[] levelParams)
    {
        return export.Declare($"{{\"quot\":{{\"kind\":\"{kind}\",\"levelParams\":[{string.Join(",", levelParams)}],\"name\":{name},\"type\":{type}}}}}", 1);
    }

    /// <summary>An inductive block of one type with its constructors and one recursor.</summary>
    /// <param name="export">The export.</param>
    /// <param name="type">The type's name.</param>
    /// <param name="typeOf">The type's type.</param>
    /// <param name="constructors">The constructors: name and type of each.</param>
    /// <param name="recursor">The recursor's name.</param>
    /// <param name="recursorType">The recursor's type.</param>
    /// <param name="rules">The right-hand side of the recursor's rule for each constructor.</param>
    /// <returns>The place of its line in <see cref="ProofExportBuilder.Lines"/>.</returns>
    public static int Inductive(this ProofExportBuilder export, long type, long typeOf, IReadOnlyList<(long Name, long Type)> constructors, long recursor, long recursorType, IReadOnlyList<long> rules)
    {
        var ctors = constructors.Select((ctor, index) =>
            $"{{\"cidx\":{index},\"induct\":{type},\"isUnsafe\":false,\"levelParams\":[],\"name\":{ctor.Name},\"numFields\":0,\"numParams\":0,\"type\":{ctor.Type}}}");
        var ruleTexts = constructors.Select((ctor, index) => $"{{\"ctor\":{ctor.Name},\"nfields\":0,\"rhs\":{rules[index]}}}");
        var rec = $"{{\"all\":[{type}],\"isUnsafe\":false,\"k\":false,\"levelParams\":[],\"name\":{recursor},\"numIndices\":0,\"numMinors\":{constructors.Count},\"numMotives\":1,\"numParams\":0,\"rules\":[{string.Join(",", ruleTexts)}],\"type\":{recursorType}}}";
        var types = $"{{\"all\":[{type}],\"ctors\":[{string.Join(",", constructors.Select(ctor => ctor.Name))}],\"isRec\":true,\"isReflexive\":false,\"isUnsafe\":false,\"levelParams\":[],\"name\":{type},\"numIndices\":0,\"numNested\":0,\"numParams\":0,\"type\":{typeOf}}}";
        return export.Declare($"{{\"inductive\":{{\"ctors\":[{string.Join(",", ctors)}],\"recs\":[{rec}],\"types\":[{types}]}}}}", constructors.Count + 2);
    }

    #endregion
}
