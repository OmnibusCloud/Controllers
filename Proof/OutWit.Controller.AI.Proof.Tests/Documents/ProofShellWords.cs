using System.Text;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// How a POSIX shell splits a simple command into words, for the words a reader's line is made of: a blank outside
/// quotes ends a word; a single quote opens text the shell takes as it is up to the next single quote; a backslash
/// outside quotes takes the next character as it is. A character the shell gives a meaning to (an expansion, a glob, a
/// redirection, an operator, a comment, a double quote) outside quotes is a value left unquoted: the words are then
/// null, since the shell would not read them back as they were.
/// </summary>
internal static class ProofShellWords
{
    #region Constants

    /// <summary>What a shell gives a meaning to outside quotes.</summary>
    private const string SPECIAL = "$`\"|&;<>()*?[]~#{}!\n\t\r";

    #endregion

    #region Functions

    /// <summary>The words of a simple command, as the shell reads them back.</summary>
    /// <param name="line">The command.</param>
    /// <returns>The words; null when a character the shell gives a meaning to stands outside quotes.</returns>
    public static List<string>? Split(string line)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        var inWord = false;
        for (var at = 0; at < line.Length; at++)
        {
            var character = line[at];
            if (character == ' ')
            {
                if (inWord)
                    words.Add(word.ToString());

                word.Clear();
                inWord = false;
                continue;
            }

            inWord = true;
            if (character == '\'')
            {
                var end = line.IndexOf('\'', at + 1);
                if (end < 0)
                    return null;

                word.Append(line, at + 1, end - at - 1);
                at = end;
                continue;
            }

            if (character == '\\')
            {
                if (at + 1 >= line.Length)
                    return null;

                word.Append(line[++at]);
                continue;
            }

            if (SPECIAL.Contains(character))
                return null;

            word.Append(character);
        }

        if (inWord)
            words.Add(word.ToString());

        return words;
    }

    #endregion
}
