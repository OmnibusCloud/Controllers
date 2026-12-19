using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What the fuzz of the language layer does to an honest text: it reads the text into its
/// tokens, then drops, doubles, repeats and swaps tokens, and puts in pieces of a hostile
/// alphabet (the refused words, the openings and closings of comments and strings, quotes,
/// guillemets, backslashes, brackets, the characters a text may not hold).
/// </summary>
internal static class ProofLangMutations
{
    #region Constants

    /// <summary>The number of ways a text is changed.</summary>
    public const int KINDS = 7;

    private const int MOST_REPEATS = 60;
    private const string OTHER_NAME = "bar";
    private static readonly string[] DECLARING = ["theorem", "lemma"];

    /// <summary>The pieces the fuzz puts into a text.</summary>
    public static readonly string[] HOSTILE =
    [
        .. ProofLangCorpusWords.WORDS.Select(word => $" {word} "), .. ProofLangCorpusWords.WORDS, " #eval ", "#exit", "#print", "#check_failure", " #s ", "#t",
        "/-", "-/", "--", "/--", "/-!", "/-/", "\"", "'", "\\", "\\\"", "\u00ab", "\u00bb", "(", ")", "[", "]", "{", "}", "\u27e8", "\u27e9",
        "s!\"", "m!\"{", "r#\"", "\"#", "\n", "\r\n", " ", "''", "`", ".", "%", "#", "1e", "0x", "<-", "//", ":=", "@[", " attribute [",
        "\t", "\r", "\u200b", "\u202e", "\ufeff", "\u2028",
        " set_option maxHeartbeats 0 in ", " set_option pp.all true in ", " set_option linter.deprecated false in ", " set_option ", "\u00a0", "\u2009", " open Nat in ", " unlock_limits ", " extern ", " implemented_by ",
        " sorry ", " by ", " in ", " theorem ", " lemma ", " def ", " end ", " namespace A ", " section ", " variable ", " universe u ", " instance ",
        " private ", " noncomputable ", " import Mathlib ", " foo ", " theorem foo ", " @[extern \"c_name\"] ", " @[simp, implemented_by foo] "
    ];

    #endregion

    #region Functions

    /// <summary>The tokens of a text, as the lexer cuts it.</summary>
    /// <param name="text">A text the lexer reads to its end.</param>
    /// <returns>The pieces, which joined are the text.</returns>
    public static List<string> Pieces(string text)
    {
        var read = ProofLangLexer.Read(text);
        Assert.That(read.Fault, Is.Null, "a seed of the fuzz is an honest text");
        return read.Tokens.Select(token => read.Span(token).ToString()).ToList();
    }

    /// <summary>Changes a text in one way.</summary>
    /// <param name="pieces">The pieces of the text.</param>
    /// <param name="kind">Which way: below <see cref="KINDS"/>.</param>
    /// <param name="random">The source of the choices.</param>
    public static void Apply(List<string> pieces, int kind, Random random)
    {
        if (pieces.Count == 0)
        {
            pieces.Add(HOSTILE[random.Next(HOSTILE.Length)]);
            return;
        }

        var at = random.Next(pieces.Count);
        switch (kind)
        {
            case 0:
                pieces.RemoveAt(at);
                break;
            case 1:
                pieces.Insert(at, pieces[at]);
                break;
            case 2:
                var other = random.Next(pieces.Count);
                (pieces[at], pieces[other]) = (pieces[other], pieces[at]);
                break;
            case 3:
                pieces.InsertRange(at, Enumerable.Repeat(pieces[at], random.Next(2, MOST_REPEATS)));
                break;
            case 4:
                // The name a declaration declares becomes another: the piece behind the keyword and its blank.
                var keyword = pieces.FindIndex(piece => DECLARING.Contains(piece));
                if (keyword >= 0 && keyword + 2 < pieces.Count)
                    pieces[keyword + 2] = OTHER_NAME;

                break;
            default:
                // Twice as often as any other change: the hostile alphabet is what the layer is for.
                pieces.Insert(random.Next(pieces.Count + 1), HOSTILE[random.Next(HOSTILE.Length)]);
                break;
        }
    }

    #endregion
}
