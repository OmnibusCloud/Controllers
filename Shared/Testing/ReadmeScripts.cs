using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OutWit.Controller.Testing;

/// <summary>
/// The script examples of a README: every fenced block without a language that is a whole job, or
/// that is nothing but statements (these are put into a job). Drawings and lists of folders are
/// neither and are left out.
/// </summary>
public static class ReadmeScripts
{
    #region Constants

    private const string FENCE = "```";

    private const string JOB = "Job:";

    private static readonly Regex COMMENT = new("~[^~]*~", RegexOptions.Singleline);

    #endregion

    #region Functions

    /// <summary>Reads the script examples of a README.</summary>
    /// <param name="path">The README.</param>
    /// <param name="placeholders">What the README calls the reader's own activities, and what stands for each when it is compiled.</param>
    /// <returns>The examples in the README's order.</returns>
    public static IReadOnlyList<Example> Read(string path, IReadOnlyDictionary<string, string>? placeholders = null)
    {
        var examples = new List<Example>();
        List<string>? block = null;
        int start = 0;
        int line = 0;

        foreach (string text in File.ReadLines(path))
        {
            line++;

            if (!text.StartsWith(FENCE, StringComparison.Ordinal))
            {
                block?.Add(text);
                continue;
            }

            if (block == null)
            {
                block = new List<string>();
                start = text.Trim() == FENCE ? line : 0;
                continue;
            }

            if (start > 0 && Script(block) is { } script)
                examples.Add(new Example(start, Title(block), Fill(script, placeholders)));

            block = null;
        }

        return examples;
    }

    private static string? Script(IReadOnlyList<string> block)
    {
        string text = string.Join('\n', block);

        if (text.TrimStart().StartsWith(JOB, StringComparison.Ordinal))
            return text;

        var statements = COMMENT.Replace(text, "").Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();

        return statements.Count > 0 && statements.All(line => line.EndsWith(';'))
            ? $"{JOB}Example()\n{{\n{text}\n}}"
            : null;
    }

    private static string Title(IReadOnlyList<string> block)
    {
        return block.First(line => line.Trim().Length > 0).Trim();
    }

    private static string Fill(string script, IReadOnlyDictionary<string, string>? placeholders)
    {
        foreach (var (name, activity) in placeholders ?? new Dictionary<string, string>())
            script = Regex.Replace(script, $@"\b{Regex.Escape(name)}\(", $"{activity}(");

        return script;
    }

    #endregion

    #region Types

    /// <summary>One example.</summary>
    /// <param name="Line">The line of its opening fence.</param>
    /// <param name="Title">Its first line.</param>
    /// <param name="Script">The script to compile.</param>
    public sealed record Example(int Line, string Title, string Script)
    {
        /// <inheritdoc />
        public override string ToString()
        {
            return $"line {Line}: {Title}";
        }
    }

    #endregion
}
