using System.Globalization;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What one preparation did: its steps, the bytes it took from the network, and what it found and
/// continued, in sentences without a path. A preparation that found everything held has no step
/// and no byte.
/// </summary>
internal sealed class ProofProfileReport
{
    #region Fields

    private readonly List<ProofProfileStepReport> m_steps = [];
    private readonly List<string> m_said = [];

    #endregion

    #region Functions

    /// <summary>Adds a step.</summary>
    /// <param name="step">The step.</param>
    public void Add(ProofProfileStepReport step)
    {
        ArgumentNullException.ThrowIfNull(step);

        m_steps.Add(step);
    }

    /// <summary>Adds a sentence about what was found or continued.</summary>
    /// <param name="sentence">The sentence, without a path.</param>
    public void Say(string sentence)
    {
        ArgumentException.ThrowIfNullOrEmpty(sentence);

        m_said.Add(sentence);
    }

    /// <summary>The report as lines of text: a line a step, then the sentences.</summary>
    /// <returns>The lines.</returns>
    public IEnumerable<string> Lines()
    {
        foreach (var step in m_steps)
        {
            yield return string.Create(CultureInfo.InvariantCulture,
                $"{step.Part} {step.Stage}: {step.Seconds:F1} s, {step.Bytes} bytes, {step.Files} files, peak {step.PeakMemory >> 20} MiB");
        }

        foreach (var sentence in m_said)
            yield return sentence;
    }

    #endregion

    #region Properties

    /// <summary>The part being made, or the last one that was: where a preparation that failed had come to; null when none was begun.</summary>
    public ProofProfilePartKind? At { get; set; }

    /// <summary>The steps, in their order.</summary>
    public IReadOnlyList<ProofProfileStepReport> Steps => m_steps;

    /// <summary>What was found and continued.</summary>
    public IReadOnlyList<string> Said => m_said;

    /// <summary>The bytes taken from the network.</summary>
    public long FetchedBytes => m_steps.Where(step => step.Stage == ProofProfileStage.Fetch).Sum(step => step.Bytes);

    /// <summary>The seconds of the steps.</summary>
    public double Seconds => m_steps.Sum(step => step.Seconds);

    #endregion
}
