using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Ledger;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// One answer the host took for a chunk: its entry in the ledger (whose <see cref="VisionLedgerAnswerData.Lie"/>
/// the settlement sets), its blobs and their digests, and its rows. The rows were read and held when the
/// answer was taken; they are read again only when the settlement compares the answer or takes it, and are let
/// go once its chunk is settled, so that a run holds the rows of one chunk at a time.
/// </summary>
internal sealed class VisionCopy
{
    #region Fields

    private readonly Func<IReadOnlyList<VisionAnnotationRow>> m_read;

    private IReadOnlyList<VisionAnnotationRow>? m_rows;

    #endregion

    #region Constructors

    /// <summary>Makes a taken answer.</summary>
    /// <param name="chunk">The index of its chunk in the plan.</param>
    /// <param name="answer">Its entry in the ledger.</param>
    /// <param name="read">How its rows are read.</param>
    public VisionCopy(int chunk, VisionLedgerAnswerData answer, Func<IReadOnlyList<VisionAnnotationRow>> read)
    {
        Chunk = chunk;
        Answer = answer;
        m_read = read;
    }

    #endregion

    #region Functions

    /// <summary>Lets the rows go; they are read again when they are asked for.</summary>
    public void Release()
    {
        m_rows = null;
    }

    #endregion

    #region Properties

    /// <summary>The index of its chunk in the plan.</summary>
    public int Chunk { get; }

    /// <summary>Its entry in the ledger.</summary>
    public VisionLedgerAnswerData Answer { get; }

    /// <summary>The fan-out it came back from.</summary>
    public string Round => Answer.Round;

    /// <summary>Whether the platform bound it to its chunk.</summary>
    public bool Bound => Answer.Bound;

    /// <summary>Its package label digest.</summary>
    public string LabelDigest => Answer.LabelDigest;

    /// <summary>The SHA-256 of its images archive.</summary>
    public string ImagesSha256 => Answer.ImagesSha256;

    /// <summary>Its images archive.</summary>
    public Guid ImagesBlobId { get; init; }

    /// <summary>The bytes of its images archive.</summary>
    public long ImagesBytes { get; init; }

    /// <summary>Its annotations blob.</summary>
    public Guid AnnotationsBlobId { get; init; }

    /// <summary>The SHA-256 of its annotations blob.</summary>
    public string AnnotationsSha256 { get; init; } = "";

    /// <summary>Its rows, in frame order: read when first asked for.</summary>
    public IReadOnlyList<VisionAnnotationRow> Rows => m_rows ??= m_read();

    #endregion
}
