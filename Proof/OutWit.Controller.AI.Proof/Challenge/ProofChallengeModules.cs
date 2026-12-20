using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Challenge;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// The rules of a <c>replay</c> challenge's modules, the same on the host's preflight and on the node that elaborates
/// them: each module passes the sanitizer, and imports only modules that are not the challenge's own (the profile's:
/// whether the revision has one is the elaboration's to say) or are the challenge's earlier modules; and every main
/// theorem is declared, with <c>sorry</c>, by one of the modules. A module may not import itself or a later module of
/// the challenge.
/// <para>
/// The sanitizer takes the list of the modules a text may import. The modules of the revision are not known before its
/// profile is made, so the list is the names the text's own header imports (read as Lean reads a header: import lines
/// after blanks and comments), less the challenge's own modules from this one on, and with the earlier ones. A header
/// this reading does not follow gives no names, and the sanitizer then refuses the import it finds.
/// </para>
/// </summary>
internal static class ProofChallengeModules
{
    #region Constants

    /// <summary>The words of a theorem the challenge names and no module declares.</summary>
    public const string UNDECLARED = "A main theorem of the challenge is declared by none of its modules with `sorry`.";

    private const string IMPORT = "import";
    private const string MODULE = "module";
    private const string PUBLIC = "public";

    #endregion

    #region Functions

    /// <summary>
    /// Checks the modules of a challenge.
    /// </summary>
    /// <param name="modules">The modules, in elaboration order, their names unique.</param>
    /// <param name="theorems">The main theorems.</param>
    /// <returns>One refusal a module refused, its place from 1 in <see cref="ProofRefusalData.Row"/> and its name in <see cref="ProofRefusalData.Id"/>; or the refusal of a theorem no module declares; none when they pass.</returns>
    /// <exception cref="ArgumentNullException">A list is null.</exception>
    public static List<ProofRefusalData> Check(IReadOnlyList<ProofChallengeModuleData> modules, IReadOnlyList<string> theorems)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(theorems);

        var refusals = new List<ProofRefusalData>();
        var declared = new HashSet<string>(StringComparer.Ordinal);
        for (var place = 0; place < modules.Count; place++)
        {
            var module = modules[place];
            var own = modules.Skip(place).Select(later => later.Name).ToHashSet(StringComparer.Ordinal);
            var allowed = HeaderImports(module.Text).Where(name => !own.Contains(name)).Concat(modules.Take(place).Select(earlier => earlier.Name));
            var result = ProofLangSanitizer.Module(module.Text, allowed);
            if (result.Refusal is { } refusal)
            {
                refusal.Row = place + 1;
                refusal.Id = Shown(module.Name);
                refusal.Field = ProofDocumentWords.FIELD_CHALLENGE;
                refusals.Add(refusal);
                continue;
            }

            declared.UnionWith(result.Value!.Theorems);
        }

        if (refusals.Count > 0)
            return refusals;

        var missing = theorems.FirstOrDefault(theorem => !declared.Contains(theorem));
        if (missing is not null)
            refusals.Add(new ProofRefusalData { Field = ProofDocumentWords.FIELD_CHALLENGE, Construct = Shown(missing), Code = ProofRefusalCodes.CHALLENGE_INVALID, Reason = UNDECLARED });

        return refusals;
    }

    /// <summary>
    /// The modules a text's header imports, read as Lean reads a header (<c>Lean.Parser.Module.header</c>): blanks and
    /// comments (a line's <c>--</c>, a nested <c>/- -/</c>) between its words; at most <c>module</c> first; then
    /// <c>import</c> lines, each with at most <c>public</c> before it and one name behind it. The reading ends at the
    /// first other word, a <c>meta import</c> among them; of an <c>import all</c> it takes the word <c>all</c>. The rules
    /// refuse both.
    /// </summary>
    /// <param name="text">The module's text.</param>
    /// <returns>The names, in their order.</returns>
    public static IReadOnlyList<string> HeaderImports(string text)
    {
        return Header(text).Names;
    }

    /// <summary>
    /// The lines of a text's header, from the first to that of its last import: where Lean places an error of the import
    /// itself.
    /// </summary>
    /// <param name="text">The module's text.</param>
    /// <returns>How many lines; 1 at the least.</returns>
    public static int HeaderLines(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return 1 + text.AsSpan(0, Header(text).End).Count('\n');
    }

    /// <summary>
    /// Whether a module's text is a file of Lean's module system: its first word, behind blanks and comments, is
    /// <c>module</c>, as Lean reads a header. Lean then elaborates it as a module and writes it in the module system's parts.
    /// </summary>
    /// <param name="text">The module's text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsModuleSystem(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var at = SkipBlanks(text, 0);
        return at >= 0 && IsWord(text, at, MODULE);
    }

    /// <summary>Whether any module of a challenge defines notation of its own, by the rules' reading of it.</summary>
    /// <param name="modules">The modules, which passed the rules (<see cref="Check"/>).</param>
    /// <returns>True when one does: the certificate then tells its reader to read the statements with that notation.</returns>
    public static bool DefinesNotation(IReadOnlyList<ProofChallengeModuleData> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);

        return modules.Any(module => ProofLangSanitizer.Module(module.Text, HeaderImports(module.Text)) is { Value.DefinesNotation: true });
    }

    /// <summary>The file a module's text is written to, below its folder: its name's parts as folders, as Lean finds a module.</summary>
    /// <param name="name">The module's name.</param>
    /// <returns>The path below the folder, without an extension.</returns>
    public static string RelativePath(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return name.Replace('.', Path.DirectorySeparatorChar);
    }

    /// <summary>The SHA-256 of a text's UTF-8 bytes, lower-case hex.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The digest.</returns>
    public static string Digest(string text)
    {
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    #endregion

    #region Tools

    /// <summary>The imports of a text's header, and where the last of them ends.</summary>
    private static (List<string> Names, int End) Header(string text)
    {
        var names = new List<string>();
        var last = 0;
        var at = SkipBlanks(text, 0);
        if (at >= 0 && IsWord(text, at, MODULE))
            at += MODULE.Length;

        while (true)
        {
            at = SkipBlanks(text, at);
            if (at >= 0 && IsWord(text, at, PUBLIC))
                at = SkipBlanks(text, at + PUBLIC.Length);

            if (at < 0 || !IsWord(text, at, IMPORT))
                return (names, last);

            at += IMPORT.Length;
            var start = at;
            while (start < text.Length && text[start] is ' ' or '\t')
                start++;

            var end = start;
            while (end < text.Length && !char.IsWhiteSpace(text[end]) && !text.AsSpan(end).StartsWith("--") && !text.AsSpan(end).StartsWith("/-"))
                end++;

            if (end == start || start == at)
                return (names, last);

            names.Add(text[start..end]);
            at = last = end;
        }
    }

    /// <summary>A name as a refusal shows it: at most 64 characters.</summary>
    private static string Shown(string name)
    {
        return name.Length <= 64 ? name : name[..64];
    }

    /// <summary>The place of the next word after blanks and comments; -1 when a comment is left open.</summary>
    private static int SkipBlanks(string text, int at)
    {
        while (at < text.Length)
        {
            if (char.IsWhiteSpace(text[at]))
            {
                at++;
            }
            else if (text.AsSpan(at).StartsWith("--"))
            {
                var end = text.IndexOf('\n', at);
                at = end < 0 ? text.Length : end + 1;
            }
            else if (text.AsSpan(at).StartsWith("/-"))
            {
                at = SkipBlock(text, at);
                if (at < 0)
                    return -1;
            }
            else
            {
                return at;
            }
        }

        return at;
    }

    /// <summary>Skips a nested block comment; -1 when it is left open.</summary>
    private static int SkipBlock(string text, int at)
    {
        var depth = 0;
        while (at < text.Length - 1)
        {
            if (text[at] == '/' && text[at + 1] == '-')
            {
                depth++;
                at += 2;
            }
            else if (text[at] == '-' && text[at + 1] == '/')
            {
                depth--;
                at += 2;
                if (depth == 0)
                    return at;
            }
            else
            {
                at++;
            }
        }

        return -1;
    }

    private static bool IsWord(string text, int at, string word)
    {
        return text.AsSpan(at).StartsWith(word, StringComparison.Ordinal) && (at + word.Length == text.Length || char.IsWhiteSpace(text[at + word.Length]));
    }

    #endregion
}
