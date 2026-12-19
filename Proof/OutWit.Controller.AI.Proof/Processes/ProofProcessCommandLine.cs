using System.Text;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// The command line of a program on Windows, as the runtime's own start of a process writes it: the
/// program in quotes, then each argument quoted when it is empty or holds a space, a tab, a line feed, a
/// vertical tab or a quote, with a quote and the backslashes before a quote or the closing quote escaped,
/// so that a program that reads its arguments the usual way reads exactly the ones given.
/// </summary>
internal static class ProofProcessCommandLine
{
    #region Constants

    private const char QUOTE = '"';
    private const char BACKSLASH = '\\';

    #endregion

    #region Functions

    /// <summary>
    /// Writes the command line.
    /// </summary>
    /// <param name="program">The program, as it is to be found.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <returns>The command line.</returns>
    /// <exception cref="ArgumentNullException">The program or the arguments are null.</exception>
    public static string Of(string program, IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(arguments);

        var line = new StringBuilder();
        line.Append(QUOTE).Append(program.Trim(QUOTE)).Append(QUOTE);
        foreach (var argument in arguments)
        {
            line.Append(' ');
            Append(line, argument ?? "");
        }

        return line.ToString();
    }

    #endregion

    #region Tools

    private static void Append(StringBuilder line, string argument)
    {
        if (argument.Length > 0 && !argument.Any(character => character is ' ' or '\t' or '\n' or '\v' or QUOTE))
        {
            line.Append(argument);
            return;
        }

        line.Append(QUOTE);
        var index = 0;
        while (index < argument.Length)
        {
            var character = argument[index++];
            if (character == BACKSLASH)
            {
                var backslashes = 1;
                while (index < argument.Length && argument[index] == BACKSLASH)
                {
                    index++;
                    backslashes++;
                }

                if (index == argument.Length)
                    line.Append(BACKSLASH, backslashes * 2);
                else if (argument[index] == QUOTE)
                    line.Append(BACKSLASH, backslashes * 2 + 1).Append(argument[index++]);
                else
                    line.Append(BACKSLASH, backslashes);

                continue;
            }

            if (character == QUOTE)
                line.Append(BACKSLASH);

            line.Append(character);
        }

        line.Append(QUOTE);
    }

    #endregion
}
