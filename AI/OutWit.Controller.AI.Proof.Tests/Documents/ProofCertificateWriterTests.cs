using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The certificate as its settled state makes it and as the writer writes it: the PFR kit's
/// certificate is the contract's example; every distinct shape the settlement can give a certificate
/// writes a certificate, a report, an integrity document and a provenance their schemas take and
/// the validator holds together; a certificate that is not what its state makes of it, or that
/// lacks a verification that ran, is refused before a byte is written.
/// </summary>
[TestFixture]
public sealed class ProofCertificateWriterTests
{
    #region Sources

    private static IEnumerable<TestCaseData> Shapes()
    {
        return ProofCertificateCombinations.Shapes().Select(shape => new TestCaseData(shape.Form, shape.Stages).SetName($"{{m}}({shape.Form}/{shape.Stages})"));
    }

    #endregion

    #region PFR Tests

    [Test]
    public void ThePfrCertificateIsTheContractsExampleTest()
    {
        var state = ProofReplaySamples.State();
        var certificate = ProofCertificateDocument.Settle(ProofReplaySamples.Data(), state);
        var written = ProofDocumentRun.Parse(ProofDocumentRun.Text(stream => ProofCertificateWriter.Write(stream, certificate, state)));

        Assert.Multiple(() =>
        {
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.CERTIFICATE).IsValid(written), Is.True);
            Assert.That(Words(written, "schema", "outcome", "execution", "assurance"), Is.EqualTo(new[] { "proof-certificate/1", "accepted", "completed", "complete" }));
            Assert.That(written.GetProperty("assurance_reasons").GetArrayLength(), Is.Zero);
            Assert.That(written.GetProperty("refusal").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(Words(written.GetProperty("dimensions"), "statement_integrity", "axiom_integrity", "kernel_verification", "execution_integrity", "source_provenance"),
                Is.EqualTo(new[] { "matched", "standard", "two_kernels", "two_machines", "declared" }), "the dimensions of a full certificate");
            Assert.That(written.GetProperty("dimensions").GetProperty("kernel_verification").GetProperty("scope").GetString(), Is.EqualTo("closure"));
            Assert.That(written.GetProperty("stages").GetProperty("fast").GetRawText(), Is.EqualTo("{\"state\":\"not_run\"}"), "the export form's fast stage is its state alone");
            Assert.That(written.GetProperty("stages").GetProperty("full").GetProperty("declarations").GetInt64(), Is.EqualTo(62_656));
            Assert.That(written.GetProperty("claim").GetProperty("allow_native").GetBoolean(), Is.False);
            Assert.That(written.GetProperty("messages").EnumerateArray().Select(message => message.GetString()), Is.EqualTo(new[] { ProofSentences.DECLARED }));
            Assert.That(written.GetProperty("recheck").GetProperty("commands").EnumerateArray().Select(line => line.GetString()), Does.Contain(
                "case \"$(uname -s)-$(uname -m)\" in Linux-x86_64) lean-4.36.0/bin/lake comparator --config comparator.json --challenge-from-export challenge.ndjson --solution-from-export solution.ndjson ;; esac"));
            Assert.That(written.GetProperty("recheck").GetProperty("measured_seconds").GetDouble(), Is.EqualTo(115.2));
        });
    }

    [Test]
    public void ThePfrRunsDocumentsAreTakenByTheirSchemasAndAgreeTest()
    {
        var run = Replay(ProofReplaySamples.State());

        Assert.Multiple(() =>
        {
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.REPORT).IsValid(ProofDocumentRun.Parse(run.Report)), Is.True, "the report");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.INTEGRITY).IsValid(ProofDocumentRun.Parse(run.Integrity)), Is.True, "the integrity");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.PROVENANCE).IsValid(ProofDocumentRun.Parse(run.Provenance)), Is.True, "the provenance");
            Assert.That(run.Violations(), Is.Empty, "the documents agree");
            Assert.That(ProofDocumentRun.Parse(run.Integrity).GetProperty("alarms").GetArrayLength(), Is.Zero, "a full certificate raises no alarm");
        });
    }

    [Test]
    public void SettlingASettledCertificateChangesNothingTest()
    {
        var state = ProofReplaySamples.State();
        var data = ProofReplaySamples.Data();
        var before = data.Clone();
        var settled = ProofCertificateDocument.Settle(data, state);

        Assert.Multiple(() =>
        {
            Assert.That(ProofCertificateDocument.Settle(settled, state).Is(settled), Is.True);
            Assert.That(data.Is(before), Is.True, "the data is left as it was");
            Assert.That(ProofCertificateWriter.Problems(settled, state), Is.Empty);
        });
    }

    #endregion

    #region Shape Tests

    [TestCaseSource(nameof(Shapes))]
    public void EveryShapeOfACertificateWritesDocumentsTheirSchemasTakeTest(string form, string stages)
    {
        var schemas = new[] { ProofDocumentWords.CERTIFICATE, ProofDocumentWords.REPORT, ProofDocumentWords.INTEGRITY, ProofDocumentWords.PROVENANCE }
            .ToDictionary(name => name, ProofDocumentRun.Schema);
        var shapes = 0;

        Assert.Multiple(() =>
        {
            foreach (var state in Distinct(form, stages))
            {
                var run = Replay(state);
                var documents = new[] { run.Certificate, run.Report, run.Integrity, run.Provenance };
                foreach (var (name, text) in schemas.Keys.Zip(documents))
                    Assert.That(schemas[name].IsValid(ProofDocumentRun.Parse(text)), Is.True, $"{name} of {Signature(state)}: {text}");

                Assert.That(run.Violations().Select(violation => $"{violation.Rule}: {violation.Detail}"), Is.Empty, Signature(state));
                Assert.That(ProofPresenceCheck.Unmet(ProofDocumentRun.Parse(run.Certificate), ProofPresenceRules.Certificate(state)), Is.Empty,
                    $"what the presence rules leave out: {Signature(state)}");
                shapes++;
            }
        });

        Assert.That(shapes, Is.GreaterThan(20), "distinct shapes written");
        TestContext.Out.WriteLine($"{form}/{stages}: {shapes} distinct shapes of a certificate written");
    }

    #endregion

    #region Refusal Tests

    [Test]
    public void ACertificateThatIsNotItsStatesIsRefusedBeforeAnythingIsWrittenTest()
    {
        var state = ProofReplaySamples.State();
        var certificate = ProofCertificateDocument.Settle(ProofReplaySamples.Data(), state);
        certificate.Outcome = ProofResultWords.KERNEL_REJECTED;
        certificate.Dimensions.ExecutionIntegrity.Binding = ProofRunWords.UNBOUND;
        using var stream = new MemoryStream();

        Assert.Multiple(() =>
        {
            Assert.That(() => ProofCertificateWriter.Write(stream, certificate, state),
                Throws.TypeOf<ProofDocumentException>().With.Message.Contains("outcome is not what").And.Message.Contains("dimensions.execution_integrity.binding"));
            Assert.That(stream.Length, Is.Zero);
        });
    }

    [Test]
    public void ACertificateWithoutAVerificationThatRanIsRefusedTest()
    {
        var state = ProofReplaySamples.State();
        var certificate = ProofCertificateDocument.Settle(ProofReplaySamples.Data(), state);
        certificate.Stages.Full.Verifications.RemoveAt(1);
        certificate.Dimensions.KernelVerification.Kernels.RemoveAt(1);

        Assert.That(ProofCertificateWriter.Problems(certificate, state), Has.Some.Contains("stages.full.verifications has no 'kernel'")
            .And.Some.Contains("dimensions.kernel_verification.kernels has no 'kernel'"));
    }

    [Test]
    public void ACertificateOfAStateWhoseKernelNeverRanListsNoKernelTest()
    {
        var state = ProofReplaySamples.State();
        state.Kernel = null;
        var certificate = ProofCertificateDocument.Settle(ProofReplaySamples.Data(), state);

        Assert.Multiple(() =>
        {
            Assert.That(certificate.Stages.Full.Verifications.Select(verification => verification.Verification), Is.EqualTo(new[] { "compare" }));
            Assert.That(certificate.Dimensions.KernelVerification.Result, Is.EqualTo(ProofRunWords.ONE_KERNEL));
            Assert.That(certificate.Messages, Does.Contain(ProofSentences.OneKernel("unavailable")));
        });
    }

    #endregion

    #region Message Tests

    [Test]
    public void TheSentencesFollowTheReasonsAndTheAlarmsTest()
    {
        var timeout = ProofReplaySamples.State();
        timeout.Kernel = new ProofStepData { Step = "kernel", Execution = "timeout", Outcome = "undetermined", CopiesAsked = 2 };

        var native = ProofReplaySamples.Data();
        native.Dimensions.AxiomIntegrity.Native = 1;

        var disagree = ProofReplaySamples.State();
        disagree.Kernel!.Outcome = ProofResultWords.KERNEL_REJECTED;

        Assert.Multiple(() =>
        {
            Assert.That(ProofCertificateDocument.Settle(ProofReplaySamples.Data(), timeout).Messages,
                Is.EqualTo(new[] { ProofSentences.DECLARED, "Only Lean's kernel accepted the closure: the second kernel did not complete (timeout)." }));
            Assert.That(ProofCertificateDocument.Settle(native, ProofReplaySamples.State()).Messages, Is.EqualTo(new[] { ProofSentences.DECLARED, ProofSentences.NATIVE }));
            Assert.That(ProofCertificateDocument.Settle(ProofReplaySamples.Data(), disagree).Messages, Is.EqualTo(new[] { ProofSentences.DECLARED, ProofSentences.KERNELS_DISAGREE }));
        });
    }

    [Test]
    public void AChallengeThatDefinesNotationSaysSoBehindTheDeclaredSourceTest()
    {
        var notation = ProofReplaySamples.State();
        notation.DefinesNotation = true;
        var native = ProofReplaySamples.Data();
        native.Dimensions.AxiomIntegrity.Native = 1;

        Assert.Multiple(() =>
        {
            Assert.That(ProofCertificateDocument.Settle(ProofReplaySamples.Data(), notation).Messages, Is.EqualTo(new[] { ProofSentences.DECLARED, ProofSentences.NOTATION }));
            Assert.That(ProofCertificateDocument.Settle(native, notation).Messages, Is.EqualTo(new[] { ProofSentences.DECLARED, ProofSentences.NOTATION, ProofSentences.NATIVE }),
                "directly behind the declared source, before every other sentence");
            Assert.That(ProofCertificateDocument.Settle(ProofReplaySamples.Data(), ProofReplaySamples.State()).Messages, Does.Not.Contain(ProofSentences.NOTATION), "only when it does");
            Assert.That(ProofSentences.NOTATION, Is.EqualTo("The challenge defines notation of its own: read its statements with it."));
        });
    }

    [TestCase("kernel_rejected", "accepted", "undetermined", ProofSentences.STAGES_DISAGREE)]
    [TestCase("accepted", "kernel_rejected", "kernel_rejected", ProofSentences.STAGES_DISAGREE_REJECTED)]
    public void TheStagesDisagreementHasTheSentenceOfItsDirectionTest(string fast, string full, string outcome, string sentence)
    {
        var state = Compiled(ProofRunWords.BOTH, ProofReplaySamples.State());
        state.Fast = Accepted(ProofResultWords.FAST);
        state.Fast.Outcome = fast;
        state.Compare!.Outcome = full;
        state.Kernel!.Outcome = full;
        var run = Replay(state);
        var certificate = ProofDocumentRun.Parse(run.Certificate);

        Assert.Multiple(() =>
        {
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(outcome));
            Assert.That(certificate.GetProperty("messages").EnumerateArray().Select(message => message.GetString()), Does.Contain(sentence));
            Assert.That(ProofDocumentRun.Parse(run.Integrity).GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString()), Does.Contain("stages_disagree"));
            Assert.That(run.Violations(), Is.Empty);
        });
    }

    [Test]
    public void ACommandQuotesEveryArgumentThatIsNotPlainTest()
    {
        var step = new ProofCertificateRecipeStepData { Program = "lake", Arguments = ["exe", "cache get", "it's", "", "a/b.lean"] };

        Assert.That(ProofCertificateDocument.Command(step), Is.EqualTo("lake exe 'cache get' 'it'\\''s' '' a/b.lean"));
    }

    #endregion

    #region Tools

    /// <summary>The documents of a replay of a state, from the PFR kit's data shaped to the state's form.</summary>
    internal static ProofDocumentRun.ReplayDocuments Replay(ProofCertificateStateData state)
    {
        var data = ProofReplaySamples.Data();
        if (state.Form == ProofRunWords.COMPILED)
        {
            data.Inputs.Compiled = new ProofCertificateCompiledData { BlobSha256 = ProofDocumentSamples.Digest("compiled form"), BlobBytes = 177_000_000, Modules = 120 };
            data.Stages.Fast = new ProofCertificateFastData { Modules = 120, Seconds = 42.5 };
        }

        var certificate = ProofCertificateDocument.Settle(data, state);
        var options = new ProofReplayOptionsData { Stages = state.Stages switch { "fast" => ProofStages.Fast, "both" => ProofStages.Both, _ => ProofStages.Full } };
        return ProofDocumentRun.Replay(certificate, state, Copies(state), ProofReplaySamples.Provenance(), ProofReplaySamples.Ledger(), options);
    }

    /// <summary>Every copy a state's fast stage, compare and kernel had: the completed ones with the step's outcome, the others with how they ended.</summary>
    private static List<ProofVerificationResultData> Copies(ProofCertificateStateData state)
    {
        var copies = new List<ProofVerificationResultData>();
        foreach (var step in new[] { state.Fast, state.Compare, state.Kernel }.OfType<ProofStepData>())
        {
            for (var copy = 0; copy < step.CopiesAsked; copy++)
            {
                var completed = copy < step.CopiesCompleted;
                copies.Add(new ProofVerificationResultData
                {
                    Verification = step.Step,
                    Execution = completed ? ProofResultWords.COMPLETED : step.Execution == ProofResultWords.COMPLETED ? ProofResultWords.UNAVAILABLE : step.Execution,
                    Outcome = completed ? step.Outcome : ProofResultWords.UNDETERMINED,
                    Seconds = completed ? 60.5 + copy : null,
                    PeakBytes = completed ? 1_000_000_000 + copy : null,
                    Sandbox = copy % 2 == 0 ? ProofResultWords.BWRAP : ProofResultWords.NONE
                });
            }
        }

        return copies;
    }

    /// <summary>
    /// The states of a shape, one a distinct document they make: over the bound and the unbound
    /// binding and a pinned or a made profile; the shape of both stages, whose product of steps is
    /// the largest by far, over the bound binding and the pinned profile only.
    /// </summary>
    private static IEnumerable<ProofCertificateStateData> Distinct(string form, string stages)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var both = stages == ProofRunWords.BOTH;
        string[] bindings = both ? [ProofRunWords.BOUND] : [ProofRunWords.BOUND, ProofRunWords.UNBOUND];
        string?[] profiles = both ? [null] : [null, ProofRunWords.COPIES];
        var families = ProofCertificateCombinations.NothingCameBack(form, stages)
            .Concat(bindings.SelectMany(binding => profiles.SelectMany(profile => ProofCertificateCombinations.Family(form, stages, binding, profile, stops: profile is null))));

        foreach (var state in families)
        {
            if (seen.Add(Signature(state)))
                yield return state;
        }
    }

    /// <summary>What decides a certificate's document: its settlement, and the members its state leaves out.</summary>
    private static string Signature(ProofCertificateStateData state)
    {
        var settled = ProofCertificateSettlement.Settle(state);
        var demands = string.Join(",", ProofPresenceRules.Certificate(state).Select(demand => $"{demand.Member}={demand.Demand}").Order(StringComparer.Ordinal));
        return $"{state.Form}/{state.Stages}/{state.Binding}/{state.ProfilePinned} {settled} {string.Join(" ", settled.AssuranceReasons)} {string.Join(" ", settled.Alarms)} {demands}";
    }

    private static ProofCertificateStateData Compiled(string stages, ProofCertificateStateData state)
    {
        state.Form = ProofRunWords.COMPILED;
        state.Stages = stages;
        state.ExportCompiled = Accepted(ProofResultWords.EXPORT_COMPILED);
        return state;
    }

    private static ProofStepData Accepted(string step)
    {
        return new ProofStepData { Step = step, Execution = "completed", Outcome = "accepted", SettledBy = "copies", CopiesAsked = 2, CopiesCompleted = 2, MachinesAgreed = 2 };
    }

    private static string?[] Words(JsonElement element, params string[] members)
    {
        return [.. members.Select(member => element.GetProperty(member) is { ValueKind: JsonValueKind.Object } part ? part.GetProperty("result").GetString() : element.GetProperty(member).GetString())];
    }

    #endregion
}
