using System.Collections.Frozen;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The parameters through which a tactic takes code of the text and has Lean compile and run it, refused in every text,
/// beside the ordinary use of the same tactic, which stays:
/// <list type="bullet">
/// <item><c>linarith</c>'s <c>oracle</c>, <c>preprocessors</c> and <c>discharger</c> (and <c>nlinarith</c>'s, and those of
/// their <c>!</c> and <c>?</c> forms), as an item of the tactic's configuration (<c>(oracle := ...)</c>, <c>+oracle</c>):
/// Mathlib evaluates the term with <c>Meta.evalExpr'</c>, which compiles it and runs it with every right of the process
/// (<c>Mathlib/Tactic/Linarith/Frontend.lean</c>, its three <c>derive_eval_expr_instance_using_meta_eval</c>);</item>
/// <item>Aesop's rule builder <c>tactic</c> in a clause <c>(add ...)</c>, of <c>aesop</c> or of any tactic built on its
/// clauses (<c>aesop_cat</c>, <c>finiteness</c> and their kin): Aesop runs the definition the clause names as a tactic
/// (<c>evalConst</c>, <c>Aesop/RuleTac/Tactic.lean</c>);</item>
/// <item>a configuration given otherwise than by named fields: <c>(config := ...)</c> and Aesop's
/// <c>(simp_config := ...)</c> take a structure instance <c>{ field := value, ... }</c> and nothing else, with no source
/// behind <c>with</c>, no <c>..</c> and no anonymous constructor as a field's value: such a value sets fields the text does
/// not name (<c>decide (config := &#x27E8;false, true, true, false&#x27E9;)</c> sets <c>native</c>);</item>
/// <item>the field or flag <c>native</c> (<c>+native</c>, <c>-native</c>, <c>(native := ...)</c>, <c>native</c> inside a
/// configuration), of <c>decide</c> and of Mathlib's <c>inclusion</c>: native evaluation compiles the text's own
/// definitions and runs them; and inside a configuration the fields <c>oracle</c>, <c>preprocessors</c> and
/// <c>discharger</c>.</item>
/// </list>
/// <para>
/// The pure routes stay a limit: <c>plausible</c>, <c>inclusion</c>, <c>trace</c>, <c>success_if_fail_with_msg</c>,
/// <c>from_lrat</c>, <c>pi_lower_bound</c> and <c>pi_upper_bound</c>, and Aesop's options, evaluate terms of the text
/// without input or output; only the wall-clock and memory caps bound them. Aesop's attribute with the builder
/// <c>tactic</c> is refused with the attributes (<see cref="ProofLangRules"/>: the word in any list of attributes), and its
/// command <c>add_aesop_rules</c> stands in no text: a module's commands are a list that does not hold it, and an item's
/// texts take no second command.
/// </para>
/// <para>
/// One pass over the tokens, the brackets matched beforehand: a time linear in the text's length.
/// </para>
/// </summary>
internal static class ProofLangTacticParameters
{
    #region Constants

    /// <summary>The field and the flag of native evaluation, of <c>decide</c> and of <c>inclusion</c>.</summary>
    public const string NATIVE = "native";

    /// <summary>Aesop's rule builder that runs a definition as a tactic.</summary>
    public const string TACTIC_BUILDER = "tactic";

    /// <summary>The words that start a tactic of linarith's frontend, each with the configuration of <c>linarith</c>.</summary>
    public static readonly FrozenSet<string> LINARITH = new[] { "linarith", "linarith!", "linarith?", "linarith?!", "nlinarith", "nlinarith!" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>linarith's parameters that take code; <c>disch</c> is the other spelling of a discharger.</summary>
    public static readonly FrozenSet<string> LINARITH_CODE = new[] { "oracle", "preprocessors", "discharger", "disch" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The items whose value is a whole configuration: <c>(config := ...)</c> of every tactic, and Aesop's <c>(simp_config := ...)</c>.</summary>
    public static readonly FrozenSet<string> CONFIGURATIONS = new[] { "config", "simp_config" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The fields a configuration may not name: <c>native</c>, and linarith's parameters that take code.</summary>
    public static readonly FrozenSet<string> FIELDS = new[] { NATIVE, "oracle", "preprocessors", "discharger" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The word that opens a clause of Aesop that adds rules: <c>(add ...)</c>.</summary>
    public const string RULE_CLAUSE = "add";

    private const string ASSIGN = ":=";
    private const string BANG = "!";
    private const string PARENTHESIS_OPEN = "(";
    private const string BRACE_OPEN = "{";
    private const string ANGLE_OPEN = "\u27e8";
    private const string DOT = ".";
    private const string WITH = "with";

    private static readonly string[] SIGNS = ["+", "-"];
    private static readonly string[] OPENINGS = ["(", "[", "{", "\u27e8", "\u2983", "@["];
    private static readonly string[] CLOSINGS = [")", "]", "}", "\u27e9", "\u2984"];

    private const string LINARITH_REFUSED = "linarith's oracle, preprocessors and discharger are code: Mathlib compiles the term given for them and runs it with every right of the process. A text gives none of them; linarith and nlinarith with their facts and other options stay.";
    private const string BUILDER_REFUSED = "Aesop's rule builder `tactic` runs a definition the text names as a tactic, with every right of the process. A text adds no rule with it; Aesop's other builders stay.";
    private const string CONFIGURATION_REFUSED = "A tactic's configuration is given by named fields only: `+flag`, `-flag`, `(field := value)`, `(config := { field := value, ... })`. Another value (a name, an anonymous constructor, a source behind `with`, `..`) sets fields the text does not name.";
    private const string NATIVE_REFUSED = "The field or flag `native` has Lean compile the text's own definitions and run them while it reads the text (native evaluation). A text does not set it.";
    private const string FIELD_REFUSED = "A configuration names no field that takes code: linarith's oracle, preprocessors and discharger are compiled and run with every right of the process.";

    #endregion

    #region Functions

    /// <summary>
    /// The first place where a text gives a tactic code through a parameter, or a configuration otherwise than by
    /// named fields.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <returns>The fault at the token that breaks the rule; null when none does.</returns>
    public static ProofLangFault? First(ProofLangText text)
    {
        var count = text.Code.Length;
        var closes = Closes(text);
        var regions = new Stack<(int Close, bool Configuration)>();
        var configurations = 0;
        var clauses = 0;
        var item = -1;

        for (var at = 0; at < count; at++)
        {
            while (regions.Count > 0 && regions.Peek().Close <= at)
            {
                if (regions.Pop().Configuration)
                    configurations--;
                else
                    clauses--;
            }

            var token = text.CodeToken(at);
            if (at == item && Item(text, at, closes, out item) is { } parameter)
                return parameter;

            if (token.Kind == ProofLangTokenKind.Symbol)
            {
                if (Symbol(text, at, configurations) is { } symbol)
                    return symbol;

                if (IsConfiguration(text, at))
                {
                    if (!text.IsSymbol(text.CodeToken(at + 3), BRACE_OPEN))
                        return ProofLangRules.Fault(text.CodeToken(at + 1), ProofRefusalCodes.COMMAND_NOT_ALLOWED, CONFIGURATION_REFUSED);

                    regions.Push((closes[at + 3], true));
                    configurations++;
                }
                else if (IsRuleClause(text, at))
                {
                    regions.Push((closes[at], false));
                    clauses++;
                }

                continue;
            }

            if (token.Kind != ProofLangTokenKind.Name)
                continue;

            if (Name(text, at, configurations, clauses) is { } name)
                return name;

            if (text.IsWord(token) && text.IsIn(token, LINARITH))
                item = at + 1 < count && text.IsSymbol(text.CodeToken(at + 1), BANG) ? at + 2 : at + 1;
        }

        return null;
    }

    #endregion

    #region Tools

    /// <summary>
    /// The fault of an item of linarith's configuration that takes code, and where the next item would stand: an item
    /// is a sign glued to a name (<c>+splitNe</c>) or a parenthesis that opens a name and <c>:=</c>
    /// (<c>(oracle := ...)</c>); anything else ends the items.
    /// </summary>
    private static ProofLangFault? Item(ProofLangText text, int at, int[] closes, out int next)
    {
        var count = text.Code.Length;
        var token = text.CodeToken(at);
        next = -1;

        ProofLangToken name;
        if (IsIn(text, token, SIGNS) && at + 1 < count && text.CodeToken(at + 1) is { Kind: ProofLangTokenKind.Name } glued && glued.Offset == token.End)
        {
            name = glued;
            next = at + 2;
        }
        else if (IsNamed(text, at))
        {
            name = text.CodeToken(at + 1);
            next = closes[at] + 1;
        }
        else
        {
            return null;
        }

        return LINARITH_CODE.Contains(text.Parts(name)[^1]) ? ProofLangRules.Fault(name, ProofRefusalCodes.COMMAND_NOT_ALLOWED, LINARITH_REFUSED) : null;
    }

    /// <summary>The fault of a symbol inside a configuration: the first dot of <c>..</c>, and an anonymous constructor as a field's value.</summary>
    private static ProofLangFault? Symbol(ProofLangText text, int at, int configurations)
    {
        if (configurations == 0)
            return null;

        var token = text.CodeToken(at);
        var glued = at + 1 < text.Code.Length && text.CodeToken(at + 1) is var next && text.IsSymbol(next, DOT) && next.Offset == token.End;
        if (text.IsSymbol(token, DOT) && glued)
            return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, CONFIGURATION_REFUSED);

        return text.IsSymbol(token, ANGLE_OPEN) && at > 0 && text.IsSymbol(text.CodeToken(at - 1), ASSIGN)
            ? ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, CONFIGURATION_REFUSED)
            : null;
    }

    /// <summary>
    /// The fault of a name: <c>native</c> as a field or a flag (before <c>:=</c>, glued behind a sign, or anywhere inside a
    /// configuration), a field that takes code or a source behind <c>with</c> inside a configuration, and Aesop's
    /// builder <c>tactic</c> inside a clause that adds rules.
    /// </summary>
    private static ProofLangFault? Name(ProofLangText text, int at, int configurations, int clauses)
    {
        var token = text.CodeToken(at);
        if (clauses > 0 && text.IsWord(token, TACTIC_BUILDER))
            return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, BUILDER_REFUSED);

        if (configurations > 0 && text.IsWord(token, WITH))
            return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, CONFIGURATION_REFUSED);

        var assigned = at + 1 < text.Code.Length && text.IsSymbol(text.CodeToken(at + 1), ASSIGN);
        var signed = at > 0 && text.CodeToken(at - 1) is var sign && IsIn(text, sign, SIGNS) && sign.End == token.Offset;
        if (configurations == 0 && !assigned && !signed)
            return null;

        var last = text.Parts(token)[^1];
        if (last == NATIVE)
            return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, NATIVE_REFUSED);

        return configurations > 0 && FIELDS.Contains(last) ? ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, FIELD_REFUSED) : null;
    }

    /// <summary>Whether a parenthesis opens an item of a whole configuration: <c>(config :=</c> or <c>(simp_config :=</c>.</summary>
    private static bool IsConfiguration(ProofLangText text, int at)
    {
        return IsNamed(text, at) && text.IsWord(text.CodeToken(at + 1)) && text.IsIn(text.CodeToken(at + 1), CONFIGURATIONS) && at + 3 < text.Code.Length;
    }

    /// <summary>Whether a parenthesis opens a clause of Aesop that adds rules: <c>(add</c>.</summary>
    private static bool IsRuleClause(ProofLangText text, int at)
    {
        return text.IsSymbol(text.CodeToken(at), PARENTHESIS_OPEN) && at + 1 < text.Code.Length && text.IsWord(text.CodeToken(at + 1), RULE_CLAUSE);
    }

    /// <summary>Whether a parenthesis opens a name and <c>:=</c>: an item of a configuration, or a named argument.</summary>
    private static bool IsNamed(ProofLangText text, int at)
    {
        return text.IsSymbol(text.CodeToken(at), PARENTHESIS_OPEN) && at + 2 < text.Code.Length && text.CodeToken(at + 1).Kind == ProofLangTokenKind.Name
               && text.IsSymbol(text.CodeToken(at + 2), ASSIGN);
    }

    /// <summary>
    /// For each token that opens a bracket, the place of the token that closes it (the number of tokens when none does);
    /// -1 for every other token. A closing bracket closes the bracket opened last, whatever its kind.
    /// </summary>
    private static int[] Closes(ProofLangText text)
    {
        var count = text.Code.Length;
        var closes = new int[count];
        var open = new Stack<int>();
        for (var at = 0; at < count; at++)
        {
            closes[at] = -1;
            var token = text.CodeToken(at);
            if (token.Kind != ProofLangTokenKind.Symbol)
                continue;

            if (IsIn(text, token, OPENINGS))
                open.Push(at);
            else if (IsIn(text, token, CLOSINGS) && open.Count > 0)
                closes[open.Pop()] = at;
        }

        while (open.Count > 0)
            closes[open.Pop()] = count;

        return closes;
    }

    private static bool IsIn(ProofLangText text, ProofLangToken token, string[] symbols)
    {
        foreach (var symbol in symbols)
        {
            if (text.IsSymbol(token, symbol))
                return true;
        }

        return false;
    }

    #endregion
}
