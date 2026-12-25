using MemoryPack;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// The intake of a round of a <c>replay</c>, with one lie for each thing it holds an answer to: what is refused and
/// under which word, that the refused copy is no answer, and that the machines asked in its place give the run the
/// certificate an honest pool gives it; what is kept and marked; and what becomes of a profile two machines agree on that is
/// not the manifest's.
/// </summary>
[TestFixture]
public sealed class ProofReplayTakeTests
{
    #region Constants

    private const string OTHER = "1111111111111111111111111111111111111111111111111111111111111111";

    #endregion

    #region Refusal Tests

    // The first copy of compare's package (of the compiled form's export, of the first batch) is the lie; every other is honest.
    [TestCase("another kind of value", ProofRunWords.EXPORT, ProofRunRefusals.UNREADABLE)]
    [TestCase("the other copy again", ProofRunWords.EXPORT, ProofRunRefusals.DUPLICATE)]
    [TestCase("no package's ticket", ProofRunWords.EXPORT, ProofRunRefusals.UNKNOWN_TICKET)]
    [TestCase("the other package's ticket", ProofRunWords.EXPORT, ProofRunRefusals.OTHER_PACKAGE)]
    [TestCase("the other verification", ProofRunWords.EXPORT, ProofRunRefusals.OTHER_PACKAGE)]
    [TestCase("another step's result", ProofRunWords.EXPORT, ProofRunRefusals.OTHER_PACKAGE)]
    [TestCase("another export", ProofRunWords.EXPORT, ProofRunRefusals.CONTENT)]
    [TestCase("another challenge's export", ProofRunWords.EXPORT, ProofRunRefusals.CONTENT)]
    [TestCase("an export for another challenge", ProofRunWords.COMPILED, ProofRunRefusals.CONTENT)]
    [TestCase("the rows of other modules", ProofRunWords.COMPILED, ProofRunRefusals.UNREADABLE)]
    [TestCase("the rows in another order", ProofRunWords.COMPILED, ProofRunRefusals.UNREADABLE)]
    [TestCase("a row short", ProofRunWords.COMPILED, ProofRunRefusals.UNREADABLE)]
    [TestCase("a module twice", ProofRunWords.COMPILED, ProofRunRefusals.UNREADABLE)]
    [TestCase("rows of another digest", ProofRunWords.COMPILED, ProofRunRefusals.UNREADABLE)]
    [TestCase("no rows", ProofRunWords.COMPILED, ProofRunRefusals.UNREADABLE)]
    public async Task AnAnswerThatIsNotItsPackagesIsRefusedTest(string lie, string form, string refusal)
    {
        using var drive = new ProofReplayDrive();
        object? other = null;
        drive.Answer = (word, package, copy) =>
        {
            if (!IsLiedTo(lie, word, package) || copy > 1)
                return null;

            var honest = drive.HonestAsync(package, copy).GetAwaiter().GetResult();
            if (lie == "the other copy again")
                return new ProofReplayDrive.Said(other ??= honest);

            return copy == 1 ? null : new ProofReplayDrive.Said(LieAsync(drive, lie, word, package, honest).GetAwaiter().GetResult());
        };
        await drive.RunAsync(await drive.SubmitAsync(form), new ProofReplayOptionsData { Stages = form == ProofRunWords.COMPILED ? ProofStages.Both : ProofStages.Full });

        var certificate = await ProofReplayRunTests.Certified(drive);
        var ledger = await ProofReplayLedger.OpenAsync(drive.Taken, drive.Blobs);
        var round = ledger.Data.Rounds.Single(entry => entry.Rejected.Count > 0);
        var lied = round.Packages.Single(record => round.Answers.Count(answer => answer.Ticket == record.Ticket) != round.Copies);
        Assert.Multiple(() =>
        {
            Assert.That(round.Rejected.Select(count => (count.Name, count.Count)), Is.EqualTo(new[] { (refusal, 1) }), "refused and counted under its word");
            Assert.That(round.Answers.Count(answer => answer.Ticket == lied.Ticket), Is.EqualTo(round.Copies - 1), "the refused copy is no answer");
            Assert.That(round.Answers.Select(answer => answer.Surplus), Has.None.True);
            Assert.That(drive.Sent[round.Word + ProofReplayStep.AGAIN], Has.Count.EqualTo(1), "its package alone is asked again");
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("accepted complete"));
        });
    }

    #endregion

    #region Surplus Tests

    [Test]
    public async Task MoreAnswersThanAPackageWasAskedForSettleNothingTest()
    {
        using var drive = new ProofReplayDrive { More = (word, package) => word == "full" && package is ProofVerificationPackageData { Verification: ProofResultWords.COMPARE } ? 1 : 0 };
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        var summary = (await drive.DocumentAsync("integrity")).GetProperty("summary");
        var round = (await ProofReplayLedger.OpenAsync(drive.Taken, drive.Blobs)).Round(ProofReplayStep.FULL, again: false)!;
        var asked = round.Packages.ToDictionary(record => record.Ticket, record => record.Verification, StringComparer.Ordinal);
        Assert.Multiple(() =>
        {
            Assert.That(round.Answers.Where(answer => answer.Surplus).Select(answer => asked[answer.Ticket]), Is.EqualTo(Enumerable.Repeat(ProofResultWords.COMPARE, 3)), "all three are marked: which is the machine's own cannot be told");
            Assert.That(drive.Sent["full again"].OfType<ProofVerificationPackageData>().Select(package => package.Verification), Is.EqualTo(new[] { ProofResultWords.COMPARE }), "three more are asked, though the three agree");
            Assert.That(summary.GetProperty("disputes").GetInt32(), Is.EqualTo(1));
            Assert.That(summary.GetProperty("lies").GetInt32(), Is.Zero);
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("accepted complete"), "the three asked after them settle it");
        });
    }

    #endregion

    #region Binding Tests

    // The copies of the full stage the platform did not bind to their package: of two, of two and then three.
    [TestCase(false, 1, "accepted partial unbound", "copies", 1)]
    [TestCase(false, 2, "accepted partial unbound", "copies", 0)]
    [TestCase(true, 1, "accepted partial unbound", "copies", 2, TestName = "{m}(two bound copies settle it, and the run still says that one was not)")]
    public async Task ACopyThePlatformDidNotBindIsNoSecondMachineTest(bool again, int unbound, string expected, string settledBy, int machines)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (word, package, copy) => !word.StartsWith("full", StringComparison.Ordinal) ? null
            : again && word == "full" && copy == 0 ? new ProofReplayDrive.Said(null)
            : word == (again ? "full again" : "full") && copy < unbound ? new ProofReplayDrive.Said(drive.HonestAsync(package, copy).GetAwaiter().GetResult(), Bound: false)
            : null;
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        var ledger = await ProofReplayLedger.OpenAsync(drive.Taken, drive.Blobs);
        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo(expected));
            foreach (var verification in ProofReplayStep.FULL.Verifications)
            {
                var ruling = ProofReplayRulings.Of(ledger, ProofReplayStep.FULL, verification).Single().Ruling;
                Assert.That((ruling.SettledBy, ruling.MachinesAgreed), Is.EqualTo((settledBy, machines)), verification);
            }
        });
    }

    #endregion

    #region Profile Tests

    // Two machines agree on a document that is not of the revision the manifest names, or not the one they name.
    [TestCase("the commit")]
    [TestCase("the version")]
    [TestCase("the build")]
    [TestCase("the id")]
    [TestCase("the manifest")]
    [TestCase("the digest")]
    public async Task AProfileThatIsNotTheManifestsIsNotTakenTest(string other)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, copy) => package is ProofProfileRequestData ? new ProofReplayDrive.Said(MadeAsync(drive, package, copy, other).GetAwaiter().GetResult()) : null;
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED, pinned: false));

        var certificate = await ProofReplayRunTests.Certified(drive);
        var ledger = await ProofReplayLedger.OpenAsync(drive.Taken, drive.Blobs);
        Assert.Multiple(() =>
        {
            Assert.That((ledger.Data.Profile, ledger.Data.ProfileData), Is.EqualTo(((ProofReplayProfileData?)null, (ProofProfileData?)null)), "no later package names it");
            Assert.That(ProofReplayStep.ROUNDS.Where(word => !word.StartsWith("profile", StringComparison.Ordinal)).SelectMany(word => drive.Sent[word]), Is.Empty, "nothing runs on it");
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED));
        });
    }

    #endregion

    #region Tools

    /// <summary>Whether the lie is told of this package: compare's, the compiled form's export, or the first batch.</summary>
    private static bool IsLiedTo(string lie, string word, object package)
    {
        return package switch
        {
            ProofVerificationPackageData { Verification: ProofResultWords.COMPARE } => word == "full" && !IsOfTheCompiledForm(lie),
            ProofCompiledPackageData { Verification: ProofResultWords.EXPORT_COMPILED } => word == "export" && lie == "an export for another challenge",
            ProofCompiledPackageData batch => word == "modules" && batch.Batch[0] == 0 && IsOfTheCompiledForm(lie) && lie != "an export for another challenge",
            _ => false
        };
    }

    private static bool IsOfTheCompiledForm(string lie)
    {
        return lie.Contains("row", StringComparison.Ordinal) || lie is "a module twice" or "an export for another challenge";
    }

    private static async Task<object> LieAsync(ProofReplayDrive drive, string lie, string word, object package, object honest)
    {
        switch (lie)
        {
            case "another kind of value":
                return "accepted";
            case "another step's result":
                return new ProofChallengeExportData { Ticket = ((ProofVerificationPackageData)package).Ticket, Execution = ProofResultWords.COMPLETED, Refusal = ProofResultWords.CHALLENGE_ERROR };
            case "an export for another challenge":
                ((ProofCompiledExportData)honest).ChallengeSha256 = OTHER;
                return honest;
        }

        if (honest is ProofVerificationResultData verified)
        {
            switch (lie)
            {
                case "no package's ticket":
                    verified.Ticket = ProofTickets.New();
                    break;
                case "the other package's ticket":
                    // As the other package's honest copy, but for a machine that was given compare's.
                    return ProofReplayDrive.Verified(drive.Sent[word].OfType<ProofVerificationPackageData>().Single(other => other.Verification == ProofResultWords.KERNEL), ProofResultWords.ACCEPTED);
                case "the other verification":
                    verified.Verification = ProofResultWords.KERNEL;
                    break;
                case "another export":
                    verified.ExportSha256 = OTHER;
                    break;
                case "another challenge's export":
                    verified.ChallengeExportSha256 = OTHER;
                    break;
            }

            return verified;
        }

        var batch = (ProofCompiledPackageData)package;
        IEnumerable<int> indices = lie switch
        {
            "the rows of other modules" => batch.Batch.Select(index => index + 1),
            "the rows in another order" => batch.Batch.AsEnumerable().Reverse(),
            "a row short" => batch.Batch.Skip(1),
            "a module twice" => batch.Batch.Skip(1).Prepend(batch.Batch[1]),
            _ => batch.Batch
        };
        var replayed = await drive.Replayed(batch, [.. indices.Select(index => new ProofModuleRowData { Index = index, Module = $"Sample.M{index}", Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED })]);
        replayed.Modules = replayed.Accepted = batch.Batch.Count;
        if (lie == "rows of another digest")
            replayed.RowsSha256 = OTHER;

        if (lie == "no rows")
            replayed.RowsBlobId = Guid.Empty;

        return replayed;
    }

    /// <summary>What a machine says it made: a document of something else, stored and named as an honest one is.</summary>
    private static async Task<ProofProfileMadeData> MadeAsync(ProofReplayDrive drive, object package, int copy, string other)
    {
        var made = (ProofProfileMadeData)await drive.HonestAsync(package, copy);
        var document = MemoryPackSerializer.Deserialize<ProofProfileData>(await File.ReadAllBytesAsync(await drive.Blobs.GetLocalPathAsync(made.Profile!.BlobId)))!;
        switch (other)
        {
            case "the commit":
                document.Mathlib.Commit = "0000000000000000000000000000000000000000";
                break;
            case "the version":
                document.Lean.Version = "4.35.0";
                break;
            case "the build":
                document.Lean.Githash = "0000000000000000000000000000000000000000";
                break;
            case "the id":
                document.Id = "lean-4.35.0-mathlib-00000000";
                break;
            case "the manifest":
                document.Environment.ManifestSha256 = OTHER;
                break;
        }

        var bytes = MemoryPackSerializer.Serialize(document);
        made.Profile.BlobId = await drive.Blobs.UploadBytesAsync(bytes, "profile.bin");
        made.Profile.Bytes = bytes.Length;
        made.Profile.Sha256 = other == "the digest" ? OTHER : ProofProfileSample.Digest(bytes);
        return made;
    }

    #endregion
}
