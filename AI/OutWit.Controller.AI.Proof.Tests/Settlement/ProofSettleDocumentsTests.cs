using System.Text;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// The documents before they are handed out: written, read back, held to each other, and stored only when they hold
/// and fit a blob.
/// </summary>
[TestFixture]
public sealed class ProofSettleDocumentsTests
{
    #region Fields

    private ProofRunRig m_rig = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_rig = new ProofRunRig();
    }

    [TearDown]
    public void TearDown()
    {
        m_rig.Dispose();
    }

    #endregion

    #region Tests

    [Test]
    public async Task DocumentsThatHoldAreStoredByTheirNamesTest()
    {
        using (var documents = Write(new ProofSettleDocuments(m_rig.Folder)))
        {
            Assert.That(documents.Hold(CancellationToken.None), Is.Empty);
            var stored = await documents.StoreAsync(m_rig.Blobs);

            Assert.That(stored.Select(document => document.Word), Is.EqualTo(ProofRunDocuments.ALL));
            Assert.That(stored.Select(document => m_rig.Blobs.NameOf(document.BlobId)), Is.EqualTo(new[] { "proof-results.jsonl", "proof-report.json", "proof-integrity.json", "proof-provenance.json" }));
            Assert.That(stored.Select(document => document.Bytes), Is.EqualTo(stored.Select(document => new FileInfo(m_rig.Blobs.PathOf(document.BlobId)).Length)));
        }

        Assert.That(Directory.GetFileSystemEntries(m_rig.Folder), Is.Empty);
    }

    [TestCase("\"verified\":1", "\"verified\":2", "fault of the controller")]
    [TestCase("\"status\":\"ok\"", "\"status\":\"no_result\"", "; and ")]
    public void DocumentsThatDoNotHoldAreAFailureInWordsTest(string part, string other, string words)
    {
        using var documents = Write(new ProofSettleDocuments(m_rig.Folder), text => text.Replace(part, other));
        Assert.That(() => documents.Hold(CancellationToken.None), Throws.InvalidOperationException.With.Message.StartsWith("The run's documents do not hold together").And.Message.Contains(words));
        Assert.That(m_rig.Blobs.Count, Is.Zero);
    }

    [Test]
    public void ADocumentLargerThanABlobIsAFailureByNameTest()
    {
        using var documents = Write(new ProofSettleDocuments(m_rig.Folder, limit: 2_000));
        Assert.That(() => documents.StoreAsync(m_rig.Blobs), Throws.InvalidOperationException.With.Message.Contains("'results' is larger").And.Message.Contains("two parts or more"));
        Assert.That(m_rig.Blobs.Count, Is.Zero, "nothing is stored when one does not fit");
        Assert.That(() => documents.EnsureSize(ProofRunDocuments.RESULTS, 2_000), Throws.Nothing, "as large as it can be");
    }

    #endregion

    #region Tools

    /// <summary>The documents of the contract's example, changed as the test wants.</summary>
    private static ProofSettleDocuments Write(ProofSettleDocuments documents, Func<string, string>? change = null)
    {
        var run = ProofDocumentRun.Check(ProofDocumentSamples.CheckRows(), ProofDocumentSamples.CheckProvenance(), ProofDocumentSamples.CheckLedger(), ProofDocumentSamples.CheckOptions(), ProofDocumentSamples.CheckProfile());
        foreach (var (word, text) in new[]
                 {
                     (ProofRunDocuments.RESULTS, string.Concat(run.Results.Select(row => row + "\n"))), (ProofRunDocuments.REPORT, run.Report), (ProofRunDocuments.INTEGRITY, run.Integrity),
                     (ProofRunDocuments.PROVENANCE, run.Provenance)
                 })
        {
            using var stream = documents.Create(word);
            stream.Write(Encoding.UTF8.GetBytes(change == null ? text : change(text)));
        }

        return documents;
    }

    #endregion
}
