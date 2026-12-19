using System.Globalization;
using System.Text;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The check of the Lean texts that reach a machine from outside, before Lean reads them: the
/// challenge and the solution of a <c>check</c> item, a module of a <c>replay</c> challenge, a
/// name. Each entry takes a text and gives the facts a caller needs or one refusal, never an
/// exception for what the text holds.
/// <para>
/// A text is taken byte for byte: nothing of it is changed. It is held, in this order, to its
/// size, to the characters it may hold, and then to everything else in the order of the text:
/// the first place that cannot be read with certainty or breaks a rule is the refusal, and it is
/// the same on every machine.
/// </para>
/// <para>
/// It is not what keeps a machine safe: Lean runs what it elaborates, and no filter of a text
/// changes that. It makes the obvious attacks refusals a person can read, and keeps a text to
/// the one shape the rest of the controller builds on.
/// </para>
/// </summary>
public static class ProofLangSanitizer
{
    #region Constants

    private const string TOO_LONG = "The text has more than {0} bytes of UTF-8, the most a text of its kind may have.";
    private const string NOT_UTF8 = "The text is no UTF-8.";
    private const string CHARACTER = "The text holds a character it may not hold: a control character other than a line end (a tab among them: Lean refuses it too), a byte order mark, a line or paragraph separator, or a character that cannot be seen or turns the direction of text.";
    private const string SCALAR = "U+{0:X4}";

    #endregion

    #region Functions

    /// <summary>
    /// Checks the challenge of a <c>check</c> item: exactly one command, <c>theorem name ... :=
    /// sorry</c> or <c>... := by sorry</c>, with at most a documentation comment before it.
    /// </summary>
    /// <param name="text">The challenge.</param>
    /// <param name="limits">The size a text may have; null: the ceilings.</param>
    /// <returns>The challenge as accepted, with the theorem's name and where its first <c>:=</c> outside brackets stands; or the refusal.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public static ProofLangResult<ProofLangChallenge> Challenge(string text, ProofLangLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (Read(text, (limits ?? ProofLangLimits.Default).MaxChallengeBytes, out var read) is { } refusal)
            return new ProofLangResult<ProofLangChallenge>(refusal);

        var shape = ProofLangItemRules.Challenge(read, ProofLangSplitter.Split(read), out var name, out var headLength);
        return First(read, ProofLangRules.First(read, module: false), Attributes(read, shape)) is { } fault
            ? new ProofLangResult<ProofLangChallenge>(Refusal(read, fault))
            : new ProofLangResult<ProofLangChallenge>(new ProofLangChallenge(text, name, headLength));
    }

    /// <summary>
    /// Checks the challenge of a <c>check</c> item that came as bytes.
    /// </summary>
    /// <param name="utf8">The challenge's bytes.</param>
    /// <param name="limits">The size a text may have; null: the ceilings.</param>
    /// <returns>The challenge as accepted, or the refusal: also when the bytes are no UTF-8.</returns>
    public static ProofLangResult<ProofLangChallenge> Challenge(ReadOnlySpan<byte> utf8, ProofLangLimits? limits = null)
    {
        return Decode(utf8, (limits ?? ProofLangLimits.Default).MaxChallengeBytes, out var text) is { } refusal
            ? new ProofLangResult<ProofLangChallenge>(refusal)
            : Challenge(text, limits);
    }

    /// <summary>
    /// Checks the solution of a <c>check</c> item against its challenge: a proof body, or exactly
    /// one declaration <c>theorem</c> or <c>lemma</c> of the challenge's name.
    /// </summary>
    /// <param name="challenge">The item's challenge, as accepted.</param>
    /// <param name="text">The solution.</param>
    /// <param name="limits">The size a text may have; null: the ceilings.</param>
    /// <returns>The solution as accepted, which says whether it is a body or a declaration; or the refusal.</returns>
    /// <exception cref="ArgumentNullException">The challenge or the text is null.</exception>
    public static ProofLangResult<ProofLangSolution> Solution(ProofLangChallenge challenge, string text, ProofLangLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(challenge);
        ArgumentNullException.ThrowIfNull(text);

        if (Read(text, (limits ?? ProofLangLimits.Default).MaxSolutionBytes, out var read) is { } refusal)
            return new ProofLangResult<ProofLangSolution>(refusal);

        var shape = ProofLangItemRules.Solution(read, ProofLangSplitter.Split(read), challenge, out var isDeclaration);
        return First(read, ProofLangRules.First(read, module: false), Attributes(read, shape)) is { } fault
            ? new ProofLangResult<ProofLangSolution>(Refusal(read, fault))
            : new ProofLangResult<ProofLangSolution>(new ProofLangSolution(challenge, text, isDeclaration));
    }

    /// <summary>
    /// Checks the solution of a <c>check</c> item that came as bytes.
    /// </summary>
    /// <param name="challenge">The item's challenge, as accepted.</param>
    /// <param name="utf8">The solution's bytes.</param>
    /// <param name="limits">The size a text may have; null: the ceilings.</param>
    /// <returns>The solution as accepted, or the refusal: also when the bytes are no UTF-8.</returns>
    /// <exception cref="ArgumentNullException">The challenge is null.</exception>
    public static ProofLangResult<ProofLangSolution> Solution(ProofLangChallenge challenge, ReadOnlySpan<byte> utf8, ProofLangLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(challenge);

        return Decode(utf8, (limits ?? ProofLangLimits.Default).MaxSolutionBytes, out var text) is { } refusal
            ? new ProofLangResult<ProofLangSolution>(refusal)
            : Solution(challenge, text, limits);
    }

    /// <summary>
    /// Checks one module of a <c>replay</c> challenge, a project's own challenge file as the project wrote it: at most
    /// <c>module</c> first (Lean's module system), then <c>import</c> lines, each of a module the caller allows, then only
    /// the commands, modifiers, attributes, options and notations of the allow-list (<see cref="ProofLangModuleWords"/>),
    /// every theorem ending with <c>sorry</c>.
    /// </summary>
    /// <param name="text">The module.</param>
    /// <param name="imports">The modules the text may import: the profile's and the challenge's earlier modules, by their full names.</param>
    /// <param name="limits">The size a text may have; null: the ceilings.</param>
    /// <returns>The module as accepted, with the modules it imports, the full names of the theorems it declares, and whether it is of the module system and defines notation; or the refusal.</returns>
    /// <exception cref="ArgumentNullException">The text or the list of modules is null.</exception>
    public static ProofLangResult<ProofLangModule> Module(string text, IEnumerable<string> imports, ProofLangLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(imports);

        if (Read(text, (limits ?? ProofLangLimits.Default).MaxModuleBytes, out var read) is { } refusal)
            return new ProofLangResult<ProofLangModule>(refusal);

        var reading = new ProofLangModuleReading();
        var shape = ProofLangModuleRules.Check(read, ProofLangSplitter.Split(read), new HashSet<string>(imports, StringComparer.Ordinal), reading);
        return First(read, ProofLangRules.First(read, module: true, reading.Atoms), Attributes(read, shape)) is { } fault
            ? new ProofLangResult<ProofLangModule>(Refusal(read, fault))
            : new ProofLangResult<ProofLangModule>(new ProofLangModule(text, reading.Imports, reading.Theorems, reading.IsModule, reading.DefinesNotation));
    }

    /// <summary>
    /// Checks one module of a <c>replay</c> challenge that came as bytes.
    /// </summary>
    /// <param name="utf8">The module's bytes.</param>
    /// <param name="imports">The modules the text may import.</param>
    /// <param name="limits">The size a text may have; null: the ceilings.</param>
    /// <returns>The module as accepted, or the refusal: also when the bytes are no UTF-8.</returns>
    /// <exception cref="ArgumentNullException">The list of modules is null.</exception>
    public static ProofLangResult<ProofLangModule> Module(ReadOnlySpan<byte> utf8, IEnumerable<string> imports, ProofLangLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(imports);

        return Decode(utf8, (limits ?? ProofLangLimits.Default).MaxModuleBytes, out var text) is { } refusal
            ? new ProofLangResult<ProofLangModule>(refusal)
            : Module(text, imports, limits);
    }

    /// <summary>
    /// Checks a name a caller hands in (a namespace an item opens, a theorem a manifest names):
    /// one Lean name of plain parts, no keyword, at most 255 bytes.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The name as accepted, or the refusal.</returns>
    /// <exception cref="ArgumentNullException">The name is null.</exception>
    public static ProofLangResult<ProofLangName> Name(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return ProofLangNameRules.Check(name) is { } refusal ? new ProofLangResult<ProofLangName>(refusal) : new ProofLangResult<ProofLangName>(new ProofLangName(name));
    }

    /// <summary>
    /// Checks one entry of the namespaces an item opens: what stands behind the word
    /// <c>open</c> on one line. An entry is names (<c>Nat Real</c>), <c>scoped</c> and names, a
    /// namespace and names of it in parentheses (<c>Nat (gcd lcm)</c>), or a namespace,
    /// <c>hiding</c> and names; every name is held to what <see cref="Name"/> holds a name to.
    /// Nothing else is an entry: no renaming, no <c>in</c>, no second line.
    /// </summary>
    /// <param name="text">The entry, without the word <c>open</c>.</param>
    /// <returns>The entry as accepted, or the refusal.</returns>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    public static ProofLangResult<ProofLangOpen> Open(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return ProofLangOpenRules.Check(text, out var written) is { } refusal ? new ProofLangResult<ProofLangOpen>(refusal) : new ProofLangResult<ProofLangOpen>(new ProofLangOpen(written));
    }

    #endregion

    #region Tools

    /// <summary>Holds a text to its size and its characters, and reads it.</summary>
    /// <returns>The refusal for the size or a character; null when the text was read.</returns>
    private static ProofRefusalData? Read(string text, int maxBytes, out ProofLangText read)
    {
        read = null!;
        if (text.Length > maxBytes || Encoding.UTF8.GetByteCount(text) > maxBytes)
            return TooLong(maxBytes);

        var place = ProofLangCharacters.FirstRefused(text, out var line);
        if (place >= 0)
        {
            var scalar = ProofLangCharacters.ScalarAt(text, place, out _);
            return new ProofRefusalData
            {
                Line = line,
                Construct = string.Format(CultureInfo.InvariantCulture, SCALAR, scalar),
                Code = ProofRefusalCodes.CHARACTER_NOT_ALLOWED,
                Reason = CHARACTER
            };
        }

        read = ProofLangLexer.Read(text);
        return null;
    }

    /// <summary>Holds bytes to the size of a text and to UTF-8, and makes the text of them.</summary>
    /// <returns>The refusal; null when the bytes are a text.</returns>
    private static ProofRefusalData? Decode(ReadOnlySpan<byte> utf8, int maxBytes, out string text)
    {
        text = "";
        if (utf8.Length > maxBytes)
            return TooLong(maxBytes);

        if (ProofLangCharacters.FirstInvalid(utf8, out var line) >= 0)
            return new ProofRefusalData { Line = line, Code = ProofRefusalCodes.CHARACTER_NOT_ALLOWED, Reason = NOT_UTF8 };

        text = Encoding.UTF8.GetString(utf8);
        return null;
    }

    private static ProofRefusalData TooLong(int maxBytes)
    {
        return new ProofRefusalData { Code = ProofRefusalCodes.TEXT_TOO_LONG, Reason = string.Format(CultureInfo.InvariantCulture, TOO_LONG, maxBytes) };
    }

    /// <summary>
    /// The fault of a text's shape, or of an attribute off the list every text may use (<see cref="ProofLangAttributeRules"/>)
    /// when that stands first: an attribute is a rule of the shape, so a refused word at the same token is the refusal.
    /// </summary>
    private static ProofLangFault? Attributes(ProofLangText read, ProofLangFault? shape)
    {
        var attribute = ProofLangAttributeRules.First(read);
        return attribute != null && (shape == null || attribute.Value.Order < shape.Value.Order) ? attribute : shape;
    }

    /// <summary>The fault that stands first in the text: what could not be read, a rule of every text, or a rule of the text's shape.</summary>
    private static ProofLangFault? First(ProofLangText read, ProofLangFault? word, ProofLangFault? shape)
    {
        var first = read.Fault;
        if (word != null && (first == null || word.Value.Order < first.Value.Order))
            first = word;

        if (shape != null && (first == null || shape.Value.Order < first.Value.Order))
            first = shape;

        return first;
    }

    private static ProofRefusalData Refusal(ProofLangText read, ProofLangFault fault)
    {
        return new ProofRefusalData
        {
            Line = fault.Line,
            Construct = fault.Length > 0 ? read.Shown(fault.Offset, fault.Length) : "",
            Code = fault.Code,
            Reason = fault.Reason
        };
    }

    #endregion
}
