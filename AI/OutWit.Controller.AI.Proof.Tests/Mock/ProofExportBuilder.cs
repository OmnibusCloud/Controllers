using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Writes a small export as the exporter writes one: a meta line, then one compact JSON object a
/// line with its keys in the order of their bytes; every name, level and expression once, with
/// the next index of its kind. It keeps count of what it wrote on its own (the constants, the
/// deepest term, the largest literal), so that a test holds the pre-check's counts to a second
/// reckoning. A test then breaks one thing: the lines are a list anyone may change.
/// </summary>
internal sealed class ProofExportBuilder
{
    #region Constants

    /// <summary>The Lean version of the meta line a builder writes.</summary>
    public const string LEAN = "4.36.0";

    /// <summary>The Lean git hash of the meta line a builder writes.</summary>
    public const string GITHASH = "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9";

    private const string NAME_KEY = "in";
    private const string LEVEL_KEY = "il";
    private const string EXPRESSION_KEY = "ie";

    private static readonly JsonSerializerOptions PLAIN = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    #endregion

    #region Fields

    private readonly Dictionary<string, long> m_written = new(StringComparer.Ordinal);
    private readonly List<int> m_depths = [];

    #endregion

    #region Constructors

    /// <summary>
    /// Starts an export.
    /// </summary>
    /// <param name="meta">Its first line; null: the meta line of <see cref="Meta"/>.</param>
    public ProofExportBuilder(string? meta = null)
    {
        Lines.Add(meta ?? Meta());
    }

    #endregion

    #region Functions

    /// <summary>The meta line as the exporter writes it.</summary>
    /// <param name="exporter">The exporter's name.</param>
    /// <param name="exporterVersion">The exporter's version.</param>
    /// <param name="format">The format's version.</param>
    /// <param name="githash">The Lean build's git hash.</param>
    /// <param name="lean">The Lean build's version.</param>
    /// <returns>The line.</returns>
    public static string Meta(string exporter = "lean4export", string exporterVersion = "3.1.0", string format = "3.1.0", string githash = GITHASH, string lean = LEAN)
    {
        return $"{{\"meta\":{{\"exporter\":{{\"name\":{Quote(exporter)},\"version\":{Quote(exporterVersion)}}},\"format\":{{\"version\":{Quote(format)}}},\"lean\":{{\"githash\":{Quote(githash)},\"version\":{Quote(lean)}}}}}}}";
    }

    /// <summary>A JSON string as the exporter writes it: every character itself but the quote, the backslash and the controls.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The string with its quotes.</returns>
    public static string Quote(string text)
    {
        return JsonSerializer.Serialize(text, PLAIN);
    }

    /// <summary>The export's bytes: every line with a line feed after it.</summary>
    /// <returns>UTF-8.</returns>
    public byte[] ToBytes()
    {
        var text = new StringBuilder();
        foreach (var line in Lines)
            text.Append(line).Append('\n');

        return Encoding.UTF8.GetBytes(text.ToString());
    }

    #endregion

    #region Names And Levels

    /// <summary>A name by its parts, each a text part, with a dot between them.</summary>
    /// <param name="dotted">The name.</param>
    /// <returns>The index of the whole name.</returns>
    public long Name(string dotted)
    {
        long name = 0;
        foreach (var part in dotted.Split('.'))
            name = Str(name, part);

        return name;
    }

    /// <summary>A name with a text part.</summary>
    /// <param name="prefix">The name it extends.</param>
    /// <param name="text">The part.</param>
    /// <param name="again">Whether to write the entry even when the export has it: a repeat.</param>
    /// <returns>The index.</returns>
    public long Str(long prefix, string text, bool again = false)
    {
        return Entry(NAME_KEY, "str", $"{{\"pre\":{prefix},\"str\":{Quote(text)}}}", again);
    }

    /// <summary>A name with a number part.</summary>
    /// <param name="prefix">The name it extends.</param>
    /// <param name="number">The part.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Num(long prefix, ulong number, bool again = false)
    {
        return Entry(NAME_KEY, "num", $"{{\"i\":{number},\"pre\":{prefix}}}", again);
    }

    /// <summary>The successor of a level.</summary>
    /// <param name="level">The level.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Succ(long level, bool again = false)
    {
        return Entry(LEVEL_KEY, "succ", $"{level}", again);
    }

    /// <summary>The maximum of two levels.</summary>
    /// <param name="first">The first.</param>
    /// <param name="second">The second.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Max(long first, long second, bool again = false)
    {
        return Entry(LEVEL_KEY, "max", $"[{first},{second}]", again);
    }

    /// <summary>The impredicative maximum of two levels.</summary>
    /// <param name="first">The first.</param>
    /// <param name="second">The second.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Imax(long first, long second, bool again = false)
    {
        return Entry(LEVEL_KEY, "imax", $"[{first},{second}]", again);
    }

    /// <summary>A level parameter.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Param(long name, bool again = false)
    {
        return Entry(LEVEL_KEY, "param", $"{name}", again);
    }

    #endregion

    #region Expressions

    /// <summary>A bound variable.</summary>
    /// <param name="number">Its number.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Bvar(ulong number, bool again = false)
    {
        return Entry(EXPRESSION_KEY, "bvar", $"{number}", again);
    }

    /// <summary>A sort.</summary>
    /// <param name="level">Its level.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Sort(long level, bool again = false)
    {
        return Entry(EXPRESSION_KEY, "sort", $"{level}", again);
    }

    /// <summary>A constant.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="levels">Its levels.</param>
    /// <returns>The index.</returns>
    public long Const(long name, params long[] levels)
    {
        return Entry(EXPRESSION_KEY, "const", $"{{\"name\":{name},\"us\":[{string.Join(",", levels)}]}}", false);
    }

    /// <summary>A constant written although the export has it: a repeat.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="levels">Its levels.</param>
    /// <returns>The index.</returns>
    public long ConstAgain(long name, params long[] levels)
    {
        return Entry(EXPRESSION_KEY, "const", $"{{\"name\":{name},\"us\":[{string.Join(",", levels)}]}}", true);
    }

    /// <summary>An application.</summary>
    /// <param name="function">The function.</param>
    /// <param name="argument">The argument.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long App(long function, long argument, bool again = false)
    {
        return Entry(EXPRESSION_KEY, "app", $"{{\"arg\":{argument},\"fn\":{function}}}", again, function, argument);
    }

    /// <summary>A lambda.</summary>
    /// <param name="name">The bound name.</param>
    /// <param name="type">The bound type.</param>
    /// <param name="body">The body.</param>
    /// <param name="mark">The binder mark.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Lam(long name, long type, long body, string mark = "default", bool again = false)
    {
        return Entry(EXPRESSION_KEY, "lam", Binder(name, type, body, mark), again, type, body);
    }

    /// <summary>A dependent arrow.</summary>
    /// <param name="name">The bound name.</param>
    /// <param name="type">The bound type.</param>
    /// <param name="body">The body.</param>
    /// <param name="mark">The binder mark.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Forall(long name, long type, long body, string mark = "default", bool again = false)
    {
        return Entry(EXPRESSION_KEY, "forallE", Binder(name, type, body, mark), again, type, body);
    }

    /// <summary>A <c>let</c>.</summary>
    /// <param name="name">The bound name.</param>
    /// <param name="type">The bound type.</param>
    /// <param name="value">The bound value.</param>
    /// <param name="body">The body.</param>
    /// <param name="nondep">Whether it is marked as not dependent.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Let(long name, long type, long value, long body, bool nondep = false, bool again = false)
    {
        var json = $"{{\"body\":{body},\"name\":{name},\"nondep\":{(nondep ? "true" : "false")},\"type\":{type},\"value\":{value}}}";
        return Entry(EXPRESSION_KEY, "letE", json, again, type, value, body);
    }

    /// <summary>A projection.</summary>
    /// <param name="typeName">The structure's name.</param>
    /// <param name="number">The field's number.</param>
    /// <param name="structure">The expression projected.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Proj(long typeName, ulong number, long structure, bool again = false)
    {
        return Entry(EXPRESSION_KEY, "proj", $"{{\"idx\":{number},\"struct\":{structure},\"typeName\":{typeName}}}", again, structure);
    }

    /// <summary>A number literal.</summary>
    /// <param name="digits">Its digits.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long NatVal(string digits, bool again = false)
    {
        LargestLiteral = Math.Max(LargestLiteral, digits.Length);
        return Entry(EXPRESSION_KEY, "natVal", $"\"{digits}\"", again);
    }

    /// <summary>A string literal.</summary>
    /// <param name="text">Its text.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long StrVal(string text, bool again = false)
    {
        return Entry(EXPRESSION_KEY, "strVal", Quote(text), again);
    }

    /// <summary>A metadata node.</summary>
    /// <param name="data">Its data: a JSON object as text.</param>
    /// <param name="expression">Its expression.</param>
    /// <param name="again">Whether to write the entry even when the export has it.</param>
    /// <returns>The index.</returns>
    public long Mdata(string data, long expression, bool again = false)
    {
        return Entry(EXPRESSION_KEY, "mdata", $"{{\"data\":{data},\"expr\":{expression}}}", again, expression);
    }

    #endregion

    #region Declarations

    /// <summary>An axiom.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="levelParams">Its level parameters.</param>
    /// <returns>The place of its line in <see cref="Lines"/>.</returns>
    public int Axiom(long name, long type, params long[] levelParams)
    {
        return Declaration($"{{\"axiom\":{{\"isUnsafe\":false,\"levelParams\":[{string.Join(",", levelParams)}],\"name\":{name},\"type\":{type}}}}}", 1);
    }

    /// <summary>A definition.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="value">Its value.</param>
    /// <param name="hints">Its reducibility hints, as JSON.</param>
    /// <param name="safety">Its safety word.</param>
    /// <returns>The place of its line in <see cref="Lines"/>.</returns>
    public int Definition(long name, long type, long value, string hints = "{\"regular\":1}", string safety = "safe")
    {
        return Declaration($"{{\"def\":{{\"all\":[{name}],\"hints\":{hints},\"levelParams\":[],\"name\":{name},\"safety\":\"{safety}\",\"type\":{type},\"value\":{value}}}}}", 1);
    }

    /// <summary>A theorem.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The place of its line in <see cref="Lines"/>.</returns>
    public int Theorem(long name, long type, long value)
    {
        Theorems++;
        return Declaration($"{{\"thm\":{{\"all\":[{name}],\"levelParams\":[],\"name\":{name},\"type\":{type},\"value\":{value}}}}}", 1);
    }

    /// <summary>An opaque constant.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The place of its line in <see cref="Lines"/>.</returns>
    public int Opaque(long name, long type, long value)
    {
        return Declaration($"{{\"opaque\":{{\"all\":[{name}],\"isUnsafe\":false,\"levelParams\":[],\"name\":{name},\"type\":{type},\"value\":{value}}}}}", 1);
    }

    /// <summary>A constant of the quotient.</summary>
    /// <param name="kind">Its kind word.</param>
    /// <param name="name">Its name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="levelParams">Its level parameters.</param>
    /// <returns>The place of its line in <see cref="Lines"/>.</returns>
    public int Quot(string kind, long name, long type, params long[] levelParams)
    {
        return Declaration($"{{\"quot\":{{\"kind\":\"{kind}\",\"levelParams\":[{string.Join(",", levelParams)}],\"name\":{name},\"type\":{type}}}}}", 1);
    }

    /// <summary>An inductive block of one type with its constructors and one recursor.</summary>
    /// <param name="type">The type's name.</param>
    /// <param name="typeOf">The type's type.</param>
    /// <param name="constructors">The constructors: name and type of each.</param>
    /// <param name="recursor">The recursor's name.</param>
    /// <param name="recursorType">The recursor's type.</param>
    /// <param name="rules">The right-hand side of the recursor's rule for each constructor.</param>
    /// <returns>The place of its line in <see cref="Lines"/>.</returns>
    public int Inductive(long type, long typeOf, IReadOnlyList<(long Name, long Type)> constructors, long recursor, long recursorType, IReadOnlyList<long> rules)
    {
        var ctors = constructors.Select((ctor, index) =>
            $"{{\"cidx\":{index},\"induct\":{type},\"isUnsafe\":false,\"levelParams\":[],\"name\":{ctor.Name},\"numFields\":0,\"numParams\":0,\"type\":{ctor.Type}}}");
        var ruleTexts = constructors.Select((ctor, index) => $"{{\"ctor\":{ctor.Name},\"nfields\":0,\"rhs\":{rules[index]}}}");
        var rec = $"{{\"all\":[{type}],\"isUnsafe\":false,\"k\":false,\"levelParams\":[],\"name\":{recursor},\"numIndices\":0,\"numMinors\":{constructors.Count},\"numMotives\":1,\"numParams\":0,\"rules\":[{string.Join(",", ruleTexts)}],\"type\":{recursorType}}}";
        var types = $"{{\"all\":[{type}],\"ctors\":[{string.Join(",", constructors.Select(ctor => ctor.Name))}],\"isRec\":true,\"isReflexive\":false,\"isUnsafe\":false,\"levelParams\":[],\"name\":{type},\"numIndices\":0,\"numNested\":0,\"numParams\":0,\"type\":{typeOf}}}";
        return Declaration($"{{\"inductive\":{{\"ctors\":[{string.Join(",", ctors)}],\"recs\":[{rec}],\"types\":[{types}]}}}}", constructors.Count + 2);
    }

    #endregion

    #region Tools

    private static string Binder(long name, long type, long body, string mark)
    {
        return $"{{\"binderInfo\":\"{mark}\",\"body\":{body},\"name\":{name},\"type\":{type}}}";
    }

    private int Declaration(string line, int constants)
    {
        Constants += constants;
        Lines.Add(line);
        return Lines.Count - 1;
    }

    /// <summary>Writes an entry with the next index of its kind, unless the export has it and no repeat is asked for.</summary>
    private long Entry(string indexKey, string kind, string value, bool again, params long[] children)
    {
        var body = $"\"{kind}\":{value}";
        var known = $"{indexKey}:{body}";
        if (!again && m_written.TryGetValue(known, out var index))
            return index;

        index = indexKey switch
        {
            NAME_KEY => NextName++,
            LEVEL_KEY => NextLevel++,
            _ => NextExpression++
        };

        if (indexKey == EXPRESSION_KEY)
            m_depths.Add(1 + (children.Length == 0 ? 0 : children.Max(child => m_depths[(int)child])));

        m_written[known] = index;
        Lines.Add(string.CompareOrdinal(kind, indexKey) < 0 ? $"{{{body},\"{indexKey}\":{index}}}" : $"{{\"{indexKey}\":{index},{body}}}");
        return index;
    }

    #endregion

    #region Properties

    /// <summary>The lines written so far, the meta line first. A test may change them.</summary>
    public List<string> Lines { get; } = [];

    /// <summary>The index the next name gets (the anonymous name is 0).</summary>
    public long NextName { get; set; } = 1;

    /// <summary>The index the next level gets (the level zero is 0).</summary>
    public long NextLevel { get; set; } = 1;

    /// <summary>The index the next expression gets.</summary>
    public long NextExpression { get; set; }

    /// <summary>The constants declared.</summary>
    public long Constants { get; private set; }

    /// <summary>The theorems among them.</summary>
    public long Theorems { get; private set; }

    /// <summary>The digits of the largest number literal.</summary>
    public int LargestLiteral { get; private set; }

    /// <summary>The deepest term.</summary>
    public int Deepest => m_depths.Count == 0 ? 0 : m_depths.Max();

    #endregion
}
