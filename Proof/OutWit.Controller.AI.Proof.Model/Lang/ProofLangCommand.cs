namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// One command of a Lean text as the splitter cut it: its keyword, where it starts, and what
/// stood before the keyword. Every member is a place among the tokens Lean's parser sees
/// (<see cref="ProofLangText.Code"/>); -1 says that the command has no such thing.
/// </summary>
/// <param name="Head">The keyword, or the word behind a hash sign.</param>
/// <param name="Start">The first token of the command: the keyword, or the first of what stood before it.</param>
/// <param name="Doc">The documentation comment before the keyword.</param>
/// <param name="Attributes">The opening of the first list of attributes before the keyword.</param>
/// <param name="Modifier">The first modifier before the keyword.</param>
/// <param name="Prefix">The first word of the first <c>open ... in</c> or <c>set_option ... in</c> before the keyword.</param>
internal readonly record struct ProofLangCommand(int Head, int Start, int Doc, int Attributes, int Modifier, int Prefix);
