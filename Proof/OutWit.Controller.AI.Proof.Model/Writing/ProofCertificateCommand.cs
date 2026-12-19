using System.Text;
using OutWit.Controller.AI.Proof.Model.Certificate;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The line of a POSIX shell a step of a reader's recipe is printed as in <c>recheck.commands</c>, derived from the
/// step's members alone, so that the line runs in <c>sh</c> as printed, from the reader's folder:
/// <list type="bullet">
/// <item>every value that is not a plain word (letters, digits and <c>. _ - / = : @ + ,</c>) is put between single
/// quotes, a single quote inside it as <c>'\''</c>, so that the shell reads it back as one word and expands nothing
/// in it;</item>
/// <item>the variables the step sets stand before its program as <c>NAME=value</c>;</item>
/// <item>a step's standard output goes to its file by <c>&gt; file</c>;</item>
/// <item>the files a step checks are given to its program on its standard input, one <c>digest  file</c> line each,
/// by <c>printf '%s  %s\n' digest file ... |</c>;</item>
/// <item>a step that runs in a folder of its own runs in a subshell, <c>( cd folder &amp;&amp; ... )</c>, so that the
/// next line starts from the reader's folder again;</item>
/// <item>a step for some platforms only runs where <c>uname</c> names one of them:
/// <c>case "$(uname -s)-$(uname -m)" in Linux-x86_64) ... ;; esac</c> (Git Bash on Windows names itself
/// <c>MINGW...</c> or <c>MSYS...</c>).</item>
/// </list>
/// A reader's program derives the same lines from the same members and holds the certificate's to them.
/// </summary>
public static class ProofCertificateCommand
{
    #region Constants

    /// <summary>The characters of a plain word, which the shell reads back as they are.</summary>
    private const string PLAIN = "._-/=:@+,";

    /// <summary>What the files a step checks are given to its program with: a digest and a file a line.</summary>
    private const string CHECK_LINES = "printf '%s  %s\\n'";

    /// <summary>The words <c>uname -s</c> and <c>uname -m</c> name each platform by, as patterns of a <c>case</c>.</summary>
    private static readonly IReadOnlyDictionary<string, string> PATTERNS = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [ProofDocumentWords.LINUX_X64] = "Linux-x86_64",
        [ProofDocumentWords.OSX_ARM64] = "Darwin-arm64",
        [ProofDocumentWords.WIN_X64] = "MINGW*-x86_64|MSYS*-x86_64"
    };

    #endregion

    #region Functions

    /// <summary>The line of a step.</summary>
    /// <param name="step">The step.</param>
    /// <returns>The line.</returns>
    /// <exception cref="ArgumentNullException">There is no step.</exception>
    /// <exception cref="ArgumentException">The step names a platform that is none of the three, or a variable whose name a shell does not take.</exception>
    public static string Line(ProofCertificateRecipeStepData step)
    {
        return TryLine(step) ?? throw new ArgumentException("A recipe's step names a platform that is none of the three, or a variable whose name a shell does not take.", nameof(step));
    }

    /// <summary>The line of a step, or null when the step names a platform that is none of the three or a variable whose name a shell does not take.</summary>
    /// <param name="step">The step.</param>
    /// <returns>The line; null when it has none.</returns>
    /// <exception cref="ArgumentNullException">There is no step.</exception>
    public static string? TryLine(ProofCertificateRecipeStepData step)
    {
        ArgumentNullException.ThrowIfNull(step);

        var line = new StringBuilder();
        if (step.Checks is { Count: > 0 } checks)
        {
            line.Append(CHECK_LINES);
            foreach (var check in checks)
                line.Append(' ').Append(Quoted(check.Sha256)).Append(' ').Append(Quoted(check.Path));

            line.Append(" | ");
        }

        foreach (var variable in step.Environment ?? [])
        {
            if (!IsName(variable.Name))
                return null;

            line.Append(variable.Name).Append('=').Append(Quoted(variable.Value)).Append(' ');
        }

        line.Append(string.Join(' ', new[] { step.Program }.Concat(step.Arguments ?? []).Select(Quoted)));
        if (step.Output is { } output)
            line.Append(" > ").Append(Quoted(output));

        var command = step.Folder is { } folder ? $"( cd {Quoted(folder)} && {line} )" : line.ToString();
        if (step.Platforms is not { Count: > 0 } platforms)
            return command;

        if (platforms.Any(platform => !PATTERNS.ContainsKey(platform)))
            return null;

        return $"case \"$(uname -s)-$(uname -m)\" in {string.Join('|', platforms.Select(platform => PATTERNS[platform]))}) {command} ;; esac";
    }

    /// <summary>A value as the shell reads it back: as it is when it is a plain word, else between single quotes.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The word.</returns>
    public static string Quoted(string? value)
    {
        if (!string.IsNullOrEmpty(value) && value.All(character => char.IsAsciiLetterOrDigit(character) || PLAIN.Contains(character)))
            return value;

        return "'" + (value ?? "").Replace("'", "'\\''", StringComparison.Ordinal) + "'";
    }

    #endregion

    #region Tools

    /// <summary>Whether a shell takes a name for a variable: a letter or an underscore, then letters, digits and underscores.</summary>
    private static bool IsName(string? name)
    {
        return !string.IsNullOrEmpty(name) && (char.IsAsciiLetter(name[0]) || name[0] == '_') && name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
    }

    #endregion
}
