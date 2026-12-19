using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The adversarial corpus of the language layer: texts written to get a refused word past the
/// sanitizer, or to make it refuse an honest text, each with what the sanitizer must make of
/// it. The characters an editor would change are built in code.
/// </summary>
internal static class ProofLangCorpus
{
    #region Constants

    private const string HEAD = "theorem foo (n : Nat) : n + 0 = n :=";

    /// <summary>Every character a text may not hold, one of each kind, with the name of its kind.</summary>
    public static readonly (int Scalar, string Kind)[] CHARACTERS =
    [
        (0x00, "a NUL"), (0x09, "a tab"), (0x0B, "a vertical tab"), (0x0C, "a form feed"), (0x1B, "an escape"), (0x7F, "a delete"), (0x85, "a next line"),
        (0xAD, "a soft hyphen"), (0x061C, "an Arabic letter mark"), (0x180E, "a Mongolian vowel separator"), (0x200B, "a zero width space"),
        (0x200D, "a zero width joiner"), (0x200E, "a left-to-right mark"), (0x200F, "a right-to-left mark"), (0x2028, "a line separator"),
        (0x2029, "a paragraph separator"), (0x202A, "a left-to-right embedding"), (0x202E, "a right-to-left override"), (0x2060, "a word joiner"),
        (0x2066, "a left-to-right isolate"), (0x2069, "a pop directional isolate"), (0xFEFF, "a byte order mark"), (0xFFFD, "a replacement character"),
        (0xE0001, "a language tag"), (0xE007F, "a cancel tag"),
        (0xA0, "a no-break space"), (0x1680, "an Ogham space mark"), (0x2000, "an en quad"), (0x2001, "an em quad"), (0x2002, "an en space"), (0x2003, "an em space"),
        (0x2004, "a three-per-em space"), (0x2005, "a four-per-em space"), (0x2006, "a six-per-em space"), (0x2007, "a figure space"), (0x2008, "a punctuation space"),
        (0x2009, "a thin space"), (0x200A, "a hair space"), (0x202F, "a narrow no-break space"), (0x205F, "a medium mathematical space"), (0x3000, "an ideographic space")
    ];

    #endregion

    #region Functions

    /// <summary>The whole corpus.</summary>
    /// <returns>Every case, each of one idea.</returns>
    public static IEnumerable<ProofLangCase> Cases()
    {
        return ProofLangCorpusWords.Cases()
            .Concat(ProofLangCorpusHashWords.Cases())
            .Concat(ProofLangCorpusHashWords.Honest())
            .Concat(ProofLangCorpusLexer.Cases())
            .Concat(ProofLangCorpusItems.Cases())
            .Concat(ProofLangCorpusModules.Cases())
            .Concat(ProofLangCorpusModuleSystem.Cases())
            .Concat(ProofLangCorpusModuleRoutes.Cases())
            .Concat(ProofLangCorpusTacticParameters.Cases())
            .Concat(ProofLangCorpusAttributes.Cases())
            .Concat(ProofLangCorpusScopes.Cases())
            .Concat(Characters());
    }

    /// <summary>The cases that are no refused word in a place: the ideas written one by one.</summary>
    /// <returns>The corpus without the cases made from the list of the words.</returns>
    public static IEnumerable<ProofLangCase> Written()
    {
        return ProofLangCorpusHashWords.Honest().Concat(ProofLangCorpusLexer.Cases()).Concat(ProofLangCorpusItems.Cases()).Concat(ProofLangCorpusModules.Cases()).Concat(ProofLangCorpusModuleSystem.Cases())
            .Concat(ProofLangCorpusModuleRoutes.Cases()).Concat(ProofLangCorpusTacticParameters.Cases()).Concat(ProofLangCorpusAttributes.Cases()).Concat(ProofLangCorpusScopes.Cases()).Concat(Characters());
    }

    #endregion

    #region Tools

    /// <summary>Each character a text may not hold: inside a proof, where a blank could stand, and inside a comment, where nothing reads it but a person.</summary>
    private static IEnumerable<ProofLangCase> Characters()
    {
        foreach (var (scalar, kind) in CHARACTERS)
        {
            var character = char.ConvertFromUtf32(scalar);
            var construct = $"U+{scalar:X4}";
            yield return new ProofLangCase($"{kind} in a proof", ProofLangCaseKind.Solution, $"{HEAD} by\n  simp{character}\n  rfl", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 2, construct);
            yield return new ProofLangCase($"{kind} in a challenge's comment", ProofLangCaseKind.Challenge, $"-- a{character}b\n{ProofLangRuns.CHALLENGE}", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 1, construct);
        }

        yield return new ProofLangCase("a carriage return alone", ProofLangCaseKind.Solution, $"{HEAD} by\r  simp", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 1, "U+000D");
        yield return new ProofLangCase("a carriage return at the end of the text", ProofLangCaseKind.Solution, $"{HEAD} by simp\r", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 1, "U+000D");
        yield return new ProofLangCase("a carriage return behind a line feed", ProofLangCaseKind.Solution, $"{HEAD} by\n\r  simp", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 2, "U+000D");
        yield return new ProofLangCase("carriage returns before line feeds", ProofLangCaseKind.Solution, $"{HEAD} by\r\n  simp\r\n", ProofLangCase.ACCEPTED);
        yield return new ProofLangCase("half of a surrogate pair", ProofLangCaseKind.Solution, $"{HEAD} by simp -- {(char)0xD83D}", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 1, "U+D83D");
        yield return new ProofLangCase("the second half of a surrogate pair first", ProofLangCaseKind.Module, $"-- {(char)0xDE00}{(char)0xD83D}", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 1, "U+DE00");
        yield return new ProofLangCase("a no-break space inside a string", ProofLangCaseKind.Solution, $"{HEAD} by exact f \"a{(char)0xA0}b\"", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 1, "U+00A0");
        yield return new ProofLangCase("a thin space between the digits of a number", ProofLangCaseKind.Module, $"def a : Nat := 10{(char)0x2009}000", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 1, "U+2009");
        yield return new ProofLangCase("the plain space and the line feed are the blanks of a text", ProofLangCaseKind.Solution, $"{HEAD}  by\n\n   simp  \n", ProofLangCase.ACCEPTED);
        yield return new ProofLangCase("letters outside ASCII and a pair of surrogates", ProofLangCaseKind.Solution, $"{HEAD} by simp -- \u03b1 \u2200 \u4e2d {char.ConvertFromUtf32(0x1F600)}", ProofLangCase.ACCEPTED);
        yield return new ProofLangCase("a refused character in a module", ProofLangCaseKind.Module, $"theorem a : True := sorry{(char)0x200B}", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 1, "U+200B");
    }

    #endregion
}
