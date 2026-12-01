namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The open brace of an interpolated string: the code between its braces is being read, and the
/// string's text goes on when they are closed.
/// </summary>
/// <param name="Quote">Where the string's opening quote stands.</param>
/// <param name="Line">The line of that quote.</param>
/// <param name="Depth">How many braces are open: 1 for the brace of the string itself.</param>
internal readonly record struct ProofLangBrace(int Quote, int Line, int Depth);
