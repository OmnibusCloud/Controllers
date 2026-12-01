namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// What a stretch of a Lean text is, as far as it decides what is a comment, what is a string
/// and where a word begins and ends.
/// </summary>
internal enum ProofLangTokenKind : byte
{
    /// <summary>Spaces and line ends between tokens.</summary>
    Blank,

    /// <summary>A comment from two dashes to the end of its line.</summary>
    LineComment,

    /// <summary>A block comment, with the comments nested in it.</summary>
    BlockComment,

    /// <summary>A documentation comment of a declaration (<c>/-- ... -/</c>).</summary>
    DocComment,

    /// <summary>A documentation comment of a module (<c>/-! ... -/</c>).</summary>
    ModuleDoc,

    /// <summary>A name, with its dots: one or more parts, each plain or between guillemets.</summary>
    Name,

    /// <summary>A name behind a backtick: a name as a value, never a keyword.</summary>
    NameLiteral,

    /// <summary>A command of a hash sign (<c>#eval</c>): the longest entry of the table of hash commands that the text starts with at a hash sign.</summary>
    HashWord,

    /// <summary>A number.</summary>
    Number,

    /// <summary>The tag of a cross-reference behind its attribute word (<c>stacks 0BC3</c>): digits and capital letters.</summary>
    Tag,

    /// <summary>A string literal that holds no brace.</summary>
    String,

    /// <summary>
    /// A piece of the text of a string that holds a brace: from the string's quote or a closing
    /// brace to an opening brace or the string's quote. What stands between two pieces is code.
    /// </summary>
    StringPiece,

    /// <summary>A raw string literal.</summary>
    RawString,

    /// <summary>A character literal.</summary>
    Character,

    /// <summary>Anything else: one character, or one of the few symbols of several characters the layer knows.</summary>
    Symbol
}
