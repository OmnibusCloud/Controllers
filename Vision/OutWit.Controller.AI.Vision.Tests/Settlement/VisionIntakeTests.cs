using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.AI.Vision.Tests.Mock;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Settlement;

/// <summary>
/// The host's reading of a fan-out, on answers made as Render makes them, in a blob store of files and without the engine:
/// each of Smt's words where its rule is broken, a node's fault counted as no answer, the platform's binding, and a
/// surplus marked in the main fan-out and refused in the dispute round.
/// </summary>
[TestFixture]
public sealed class VisionIntakeTests
{
    #region Fields

    private string m_folder = null!;

    private VisionTestBlobService m_blobs = null!;

    private VisionPlan m_plan = null!;

    #endregion

    #region Setup

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), $"witai_vision_intake_{Guid.NewGuid():N}");
        m_blobs = new VisionTestBlobService(m_folder);
        var scene = Guid.NewGuid();
        m_plan = new VisionPlan([VisionRigAnswers.Chunk(scene, 1, [1, 2, 3, 4]), VisionRigAnswers.Chunk(scene, 1, [5, 6, 7, 8])]);
    }

    [TearDown]
    public void TearDown()
    {
        VisionRigModules.TryDelete(m_folder);
    }

    #endregion

    #region Taken Tests

    [Test]
    public async Task AnHonestAnswerIsTakenAndItsRowsReadAgainTest()
    {
        var answer = await AnswerAsync(0);
        var round = await MainAsync(answer);
        var copy = round.Of(0).Single();

        Assert.Multiple(() =>
        {
            Assert.That(copy.LabelDigest, Is.EqualTo(answer.LabelDigest));
            Assert.That(copy.ImagesSha256, Is.EqualTo(answer.ImagesSha256));
            Assert.That(copy.Bound, Is.False, "nothing was told of it");
            Assert.That(copy.Rows.Select(row => row.Frame), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(round.UnboundResults, Is.EqualTo(1));
            Assert.That(round.Rejected, Is.Empty);
            Assert.That(round.ReturnedFor(0), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task TheRowsAreReadAgainWhenTheServersTemporaryCopyIsGoneTest()
    {
        var answer = await AnswerAsync(0);
        m_blobs.Fleeting = true;
        var copy = (await MainAsync(answer)).Of(0).Single();
        m_blobs.DeleteCopies();

        Assert.That(copy.Rows.Select(row => row.Frame), Is.EqualTo(new[] { 1, 2, 3, 4 }));
    }

    [Test]
    public async Task ACopyThatGoesAwayBeforeItIsReadIsAskedForOnceMoreTest()
    {
        var blob = await m_blobs.UploadBytesAsync([1, 2, 3], "rows.jsonl");
        var missing = 1;

        var bytes = await VisionBlobFile.ReadAsync(m_blobs, blob, path => missing-- > 0 ? throw new FileNotFoundException() : File.ReadAllBytes(path));

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.ThrowsAsync<FileNotFoundException>(() => VisionBlobFile.ReadAsync<byte[]>(m_blobs, blob, _ => throw new FileNotFoundException()), "twice is gone");
        });
    }

    #endregion

    #region Refusal Tests

    [Test]
    public async Task AnAnswerNamingNoChunkOfTheFanOutIsAnUnknownTicketTest()
    {
        var stray = await AnswerAsync(0);
        stray.TaskIndex = 99;
        var other = await AnswerAsync(1);
        var main = await MainAsync(stray);
        var dispute = await VisionSettlement.ReadDisputeAsync(m_plan, [m_plan.Chunks[0]], [other], new VisionIntakeContext(m_blobs), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(main.Rejected, Is.EqualTo(new[] { VisionRunWords.UNKNOWN_TICKET }));
            Assert.That(main.Answers, Is.Empty, "it is put to no chunk");
            Assert.That(dispute.Rejected, Is.EqualTo(new[] { VisionRunWords.UNKNOWN_TICKET }), "a chunk of the plan this fan-out did not send");
        });
    }

    [Test]
    public async Task AnAnswerReturnedForAnotherChunksTaskIsOtherPackageTest()
    {
        var foreign = await AnswerAsync(0);
        VisionAnswerBindings.Bind(m_plan.Chunks[1], foreign);
        var twice = await AnswerAsync(0);
        VisionAnswerBindings.Bind(m_plan.Chunks[0], twice);
        VisionAnswerBindings.Bind(m_plan.Chunks[1], twice);
        var bound = await AnswerAsync(1);
        VisionAnswerBindings.Bind(m_plan.Chunks[1], bound);
        var round = await MainAsync(foreign, twice, bound);

        Assert.Multiple(() =>
        {
            Assert.That(round.Rejected, Is.EqualTo(new[] { VisionRunWords.OTHER_PACKAGE, VisionRunWords.OTHER_PACKAGE }), "returned for chunk 1, naming chunk 0; told for two");
            Assert.That(round.AnswersOf(1).Count(answer => answer.Refusal == VisionRunWords.OTHER_PACKAGE), Is.EqualTo(1), "put to the chunk it came back for");
            Assert.That(round.Of(1).Single().Bound, Is.True);
            Assert.That(round.Of(0), Is.Empty);
            Assert.That(round.BoundResults, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task TheSameBlobsTwiceAreADuplicateTest()
    {
        var first = await AnswerAsync(0);
        var round = await MainAsync(first, first.Clone());

        Assert.Multiple(() =>
        {
            Assert.That(round.Rejected, Is.EqualTo(new[] { VisionRunWords.DUPLICATE }));
            Assert.That(round.Of(0), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task BytesThatAreNotTheirDigestAreUnreadableTest()
    {
        var wrong = await AnswerAsync(0);
        wrong.ImagesSha256 = VisionSettleCases.Sha256("another archive");
        var missing = await AnswerAsync(0);
        missing.AnnotationsBlobId = Guid.NewGuid();
        var noDigest = await AnswerAsync(1);
        noDigest.AnnotationsSha256 = "not a digest";
        var round = await MainAsync(wrong, missing, noDigest);

        Assert.That(round.Rejected, Is.EqualTo(Enumerable.Repeat(VisionRunWords.UNREADABLE, 3)));
    }

    [TestCase(VisionRigBehaviours.FOREIGN_ROWS)]
    [TestCase(VisionRigBehaviours.BROKEN_ARCHIVE)]
    public async Task AnswersThatDoNotHoldAreContentTest(string behaviour)
    {
        var round = await MainAsync(await AnswerAsync(0, behaviour));

        Assert.That(round.Rejected, Is.EqualTo(new[] { VisionRunWords.CONTENT }));
    }

    [Test]
    public async Task WordsAndNumbersThatAreNotRendersAreContentTest()
    {
        var claimed = await AnswerAsync(0);
        claimed.LabelDigest = VisionSettleCases.Sha256("another chunk's labels");
        var counted = await AnswerAsync(0);
        counted.Frames = 3;
        var named = await AnswerAsync(1);
        named.BlenderVersion = "Blender 5.1.0 (a custom build)";
        var reader = await AnswerAsync(1);
        reader.ReaderVersion = "TinyEXR.NET 1.3.0 patched";
        var round = await MainAsync(claimed, counted, named, reader);

        Assert.That(round.Rejected, Is.EqualTo(Enumerable.Repeat(VisionRunWords.CONTENT, 4)));
    }

    [Test]
    public async Task RowsOfAnotherResolutionThanTheTasksAreContentTest()
    {
        var chunk = m_plan.Chunks[0];
        chunk.Options.ResolutionX = 32;
        chunk.Options.ResolutionY = 32;
        var round = await MainAsync(await AnswerAsync(0));

        Assert.That(round.Rejected, Is.EqualTo(new[] { VisionRunWords.CONTENT }), "64 by 64 rows for a task of 32 by 32");
    }

    #endregion

    #region Fault Tests

    [Test]
    public async Task ANodesFaultIsNoAnswerAndNoRefusalTest()
    {
        var fault = await AnswerAsync(0, VisionRigBehaviours.FAULT);
        var dressed = await AnswerAsync(1);
        dressed.Fault = RenderAnnotatedFault.BLENDER_FAILED;
        var round = await MainAsync(fault, dressed);

        Assert.Multiple(() =>
        {
            Assert.That(round.Faults, Is.EqualTo(new[] { RenderAnnotatedFault.BLENDER_FAILED }));
            Assert.That(round.AnswersOf(0).Single().Fault, Is.EqualTo(RenderAnnotatedFault.BLENDER_FAILED));
            Assert.That(round.Fate(0), Is.EqualTo(VisionRunWords.NODE_FAULT));
            Assert.That(round.Rejected, Is.EqualTo(new[] { VisionRunWords.CONTENT }), "a fault carries no blob");
            Assert.That(round.Unanswered, Is.EqualTo(new[] { 0, 1 }));
        });
    }

    #endregion

    #region Read Tests

    [Test]
    public async Task EveryArchiveIsReadOnceTakenOrRefusedTest()
    {
        var honest = await AnswerAsync(0);
        var wrong = await AnswerAsync(0, platform: 1);
        wrong.ImagesSha256 = VisionSettleCases.Sha256("another archive");
        var broken = await AnswerAsync(1, VisionRigBehaviours.BROKEN_ARCHIVE);
        var foreign = await AnswerAsync(1, VisionRigBehaviours.FOREIGN_ROWS);
        var answers = new[] { honest, wrong, broken, foreign };
        var bytes = answers.Sum(answer => m_blobs.Read(answer.ImagesBlobId).LongLength);
        var context = new VisionIntakeContext(m_blobs);

        var round = await VisionSettlement.ReadMainAsync(m_plan, answers, context, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(round.Rejected, Is.EquivalentTo(new[] { VisionRunWords.UNREADABLE, VisionRunWords.CONTENT, VisionRunWords.CONTENT }));
            Assert.That(round.Of(0), Has.Count.EqualTo(1));
            Assert.That(context.Reads.Archives, Is.EqualTo(4), "every archive whose annotations are their digest");
            Assert.That(context.Reads.ArchiveBytes, Is.EqualTo(bytes));
            Assert.That(context.Reads.ArchiveBytesRead, Is.EqualTo(bytes),
                "each once: the one taken, the one that is not its digest, the one the checker refuses part way, the one whose rows do not hold");
            Assert.That(context.Reads.AnnotationsRead, Is.EqualTo(4));
        });

        _ = round.Of(0).Single().Rows;
        Assert.That(context.Reads.AnnotationsRead, Is.EqualTo(5), "a taken answer's rows are read again when they are asked for");
    }

    #endregion

    #region Surplus Tests

    [Test]
    public async Task MoreAnswersThanAskedAreMarkedOrRefusedTest()
    {
        var main = await MainAsync(await AnswerAsync(0), await AnswerAsync(0, platform: 1), await AnswerAsync(0, platform: 2));
        var dispute = await VisionSettlement.ReadDisputeAsync(m_plan, [m_plan.Chunks[0]],
            [await AnswerAsync(0), await AnswerAsync(0), await AnswerAsync(0, platform: 1), await AnswerAsync(0, platform: 2)], new VisionIntakeContext(m_blobs), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(main.Surplus, Is.EquivalentTo(new[] { 0 }), "three answers of the two asked for go to a dispute");
            Assert.That(main.Of(0), Has.Count.EqualTo(3));
            Assert.That(dispute.Of(0), Is.Empty, "which of four is an answer cannot be told, so none is");
            Assert.That(dispute.Rejected, Is.EqualTo(Enumerable.Repeat(VisionRunWords.SURPLUS, 4)));
            Assert.That(dispute.AnswersOf(0).Select(answer => answer.Refusal), Is.All.EqualTo(VisionRunWords.SURPLUS));
        });
    }

    #endregion

    #region Tools

    private Task<RenderAnnotatedBatchData> AnswerAsync(int chunk, string behaviour = VisionRigBehaviours.HONEST, int platform = 0)
    {
        return VisionRigAnswers.AnswerAsync(m_blobs, m_plan.Chunks[chunk], VisionRigFrames.Labels, platform, behaviour);
    }

    private Task<VisionRound> MainAsync(params RenderAnnotatedBatchData?[] returned)
    {
        return VisionSettlement.ReadMainAsync(m_plan, returned, new VisionIntakeContext(m_blobs), CancellationToken.None);
    }

    #endregion
}
