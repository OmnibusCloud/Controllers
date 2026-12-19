using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// Keeps what a preparation tells of itself, and lets a test act at a step or at a byte.
/// </summary>
internal sealed class ProofProfileProgressLog : IProofProfileProgress
{
    #region Fields

    private readonly object m_lock = new();
    private readonly List<string> m_steps = [];
    private readonly List<(string Step, long Done, long Total)> m_bytes = [];

    #endregion

    #region IProofProfileProgress

    /// <inheritdoc />
    public void Planned(long bytes)
    {
        PlannedBytes = bytes;
    }

    /// <inheritdoc />
    public void Step(ProofProfilePartKind part, ProofProfileStage stage)
    {
        lock (m_lock)
            m_steps.Add($"{part} {stage}");

        OnStep?.Invoke(part, stage);
    }

    /// <inheritdoc />
    public void Bytes(ProofProfilePartKind part, ProofProfileStage stage, long done, long total)
    {
        lock (m_lock)
            m_bytes.Add(($"{part} {stage}", done, total));

        OnBytes?.Invoke(part, stage, done, total);
    }

    #endregion

    #region Functions

    /// <summary>What was told of the bytes of a step.</summary>
    /// <param name="step">The step: the part and the stage.</param>
    /// <returns>The bytes done and in all, in the order they were told.</returns>
    public IReadOnlyList<(long Done, long Total)> Of(string step)
    {
        lock (m_lock)
            return m_bytes.Where(told => told.Step == step).Select(told => (told.Done, told.Total)).ToList();
    }

    #endregion

    #region Properties

    /// <summary>Called at every step.</summary>
    public Action<ProofProfilePartKind, ProofProfileStage>? OnStep { get; init; }

    /// <summary>Called at every word of bytes.</summary>
    public Action<ProofProfilePartKind, ProofProfileStage, long, long>? OnBytes { get; init; }

    /// <summary>What the preparation said it would fetch; -1: nothing yet.</summary>
    public long PlannedBytes { get; private set; } = -1;

    /// <summary>The steps, each the part and the stage.</summary>
    public IReadOnlyList<string> Steps
    {
        get
        {
            lock (m_lock)
                return [.. m_steps];
        }
    }

    #endregion
}
