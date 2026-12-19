using System.Collections.Concurrent;
using System.Text;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// Cuts what a pooled process writes on its standard output into answers: the read-eval-print
/// loop writes each answer as a JSON object over one or more lines and a blank line behind it.
/// The lines of an answer are kept up to a bound; an answer past the bound, or with a line too
/// long to read, is handed on spoiled (an empty text), never held whole. Blank lines before an
/// answer are skipped. The lines come on the reader's thread, the answers are taken on another.
/// </summary>
internal sealed class ProofPoolReplAnswers : IProofProcessSink
{
    #region Constants

    /// <summary>The longest answer kept, in characters: what an item's errors, some hundreds at the most in practice, and its report take is far below it.</summary>
    public const int ANSWER_CAP = 16 << 20;

    #endregion

    #region Fields

    private readonly BlockingCollection<string> m_answers = new();
    private readonly StringBuilder m_text = new();
    private bool m_started;
    private bool m_spoiled;

    #endregion

    #region Functions

    /// <inheritdoc />
    public void Line(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            if (m_started)
                Hand();

            return;
        }

        m_started = true;
        if (m_spoiled)
            return;

        if (m_text.Length + line.Length + 1 > ANSWER_CAP)
        {
            Spoil();
            return;
        }

        m_text.Append(line).Append('\n');
    }

    /// <inheritdoc />
    public void Overlong(long length)
    {
        m_started = true;
        Spoil();
    }

    /// <summary>
    /// Takes the next answer, waiting at most the given time.
    /// </summary>
    /// <param name="wait">How long to wait.</param>
    /// <param name="answer">The answer's text; empty when it was spoiled.</param>
    /// <returns>Whether an answer came.</returns>
    public bool TryTake(TimeSpan wait, out string answer)
    {
        if (m_answers.TryTake(out var taken, wait))
        {
            answer = taken;
            return true;
        }

        answer = "";
        return false;
    }

    #endregion

    #region Tools

    private void Spoil()
    {
        m_spoiled = true;
        m_text.Clear();
    }

    private void Hand()
    {
        m_answers.Add(m_spoiled ? "" : m_text.ToString());
        m_text.Clear();
        m_started = false;
        m_spoiled = false;
    }

    #endregion
}
