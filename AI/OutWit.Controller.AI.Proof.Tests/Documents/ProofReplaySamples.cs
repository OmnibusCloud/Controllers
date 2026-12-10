using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Challenge;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;
using static OutWit.Controller.AI.Proof.Tests.Documents.ProofDocumentSamples;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The data of the PFR kit's certificate in short (PFR's main theorem, the export form, the full
/// stage on the check profile's revision): the run's data of the certificate, the settled state of
/// its steps, every copy's result, and what the run ran with. The export's size, its SHA-256 after
/// decompression, its Lean build, the project's commit and the pre-check's counts are PFR's own, as
/// this repository pins them; the times and peaks are the kit's as measured; the other digests are
/// made for the example.
/// </summary>
internal static class ProofReplaySamples
{
    #region Constants

    public const string THEOREM = "Marton.pfr_conjecture";
    public const string EXPORT_SHA256 = "35cbfb2fd2ca1a743d46287099cb26fb238ced8e656a912808b039484f150c02";
    public const long EXPORT_BYTES = 472_539_390;
    public const string PROJECT_COMMIT = "54dc86a9c2eb28daf5b9f7593205cdc12345f27c";

    /// <summary>The challenge's one module, in short.</summary>
    public const string CHALLENGE = "import Mathlib\n\nnamespace Marton\n\ntheorem pfr_conjecture : PFRStatement := sorry\n\nend Marton\n";

    private static readonly string[] STANDARD = ["Classical.choice", "Quot.sound", "propext"];

    #endregion

    #region Functions

    /// <summary>The settled state of the PFR kit's steps: every step on two bound copies.</summary>
    public static ProofCertificateStateData State()
    {
        return new ProofCertificateStateData
        {
            Form = ProofRunWords.EXPORT,
            Stages = ProofRunWords.FULL,
            ProfilePinned = true,
            Binding = ProofRunWords.BOUND,
            ChallengeExport = Step(ProofResultWords.CHALLENGE_EXPORT),
            Caps = new ProofStepData { Step = ProofRunRefusals.CAPS, Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED },
            Precheck = Step(ProofRunRefusals.PRECHECK),
            Compare = Step(ProofResultWords.COMPARE, [.. STANDARD]),
            Kernel = Step(ProofResultWords.KERNEL)
        };
    }

    /// <summary>The run's data of the PFR kit's certificate, before its state settles it.</summary>
    public static ProofCertificateData Data()
    {
        var challenge = CHALLENGE;
        return new ProofCertificateData
        {
            Claim = new ProofCertificateClaimData
            {
                Theorems = [new ProofTheoremData { Name = THEOREM, Axioms = null }],
                Challenge = new ProofCertificateChallengeData
                {
                    Source = ProofRunWords.SUBMITTER,
                    Modules = [new ProofChallengeModuleData { Name = "PFRPalomar.Challenge", Text = challenge, Sha256 = Digest(challenge) }],
                    Sha256 = Digest("PFR challenge document"),
                    ExportSha256 = Digest("PFR challenge export"),
                    ExportBytes = 77_392_716
                },
                PermittedAxioms = [.. STANDARD]
            },
            Dimensions = new ProofCertificateDimensionsData
            {
                StatementIntegrity = new ProofCertificateStatementData { MatcherVersion = LEAN },
                AxiomIntegrity = new ProofCertificateAxiomsData { Native = 0 },
                KernelVerification = new ProofCertificateKernelsData
                {
                    Kernels =
                    [
                        new ProofCertificateKernelData { Name = ProofDocumentWords.KERNEL_LEAN, Version = LEAN, Verification = ProofResultWords.COMPARE },
                        new ProofCertificateKernelData { Name = ProofDocumentWords.KERNEL_NANODA, Version = "0.4.17", Verification = ProofResultWords.KERNEL }
                    ]
                },
                SourceProvenance = new ProofCertificateSourceData { Project = new ProofReplayManifestProjectData { Name = "PFR", Url = "https://github.com/teorth/pfr", Commit = PROJECT_COMMIT } }
            },
            Inputs = new ProofCertificateInputsData
            {
                ManifestSha256 = Digest("PFR manifest"),
                Export = new ProofCertificateExportData
                {
                    BlobSha256 = Digest("PFR export blob"),
                    BlobBytes = 80_948_380,
                    Compression = ProofRunWords.ZSTD,
                    Sha256 = EXPORT_SHA256,
                    Bytes = EXPORT_BYTES,
                    Verified = true,
                    Meta = new ProofExportMetaData { Verdict = ProofExportCodes.ACCEPTED, Exporter = ProofDocumentWords.EXPORTER, ExporterVersion = "3.1.0", Format = "3.1.0", Lean = LEAN, LeanGithash = LEAN_GITHASH },
                    Precheck = Precheck()
                }
            },
            Versions = new ProofCertificateVersionsData
            {
                Lean = $"{LEAN} ({LEAN_GITHASH})",
                Mathlib = MATHLIB,
                Profile = new ProofCertificateProfileData { Id = ProofCheckOptionsRules.DEFAULT_PROFILE, ManifestSha256 = CheckProfile().Environment.ManifestSha256, MachinesAgreed = 2, ReproducedFromSource = true },
                Toolchain = new ProofCertificateToolchainData { Lean = LEAN, Archives = [.. CheckProfile().Lean.Archives] },
                Controller = CONTROLLER,
                Model = MODEL
            },
            Stages = new ProofCertificateStagesData
            {
                Full = new ProofCertificateFullData
                {
                    Verifications =
                    [
                        Verification(ProofResultWords.COMPARE, ProofDocumentWords.PROGRAM_COMPARATOR, ProofDocumentWords.KERNEL_LEAN, LEAN, "Your solution is okay!", 115.2, 1_449_551_462, 3L << 30, 725),
                        Verification(ProofResultWords.KERNEL, ProofDocumentWords.PROGRAM_NANODA, ProofDocumentWords.KERNEL_NANODA, "0.4.17", "", 84.613, 1_073_217_536, 3L << 29, 725)
                    ],
                    Declarations = Precheck().Constants
                }
            },
            Recheck = Recheck()
        };
    }

    /// <summary>Every copy's result of the PFR kit's full stage, in the order the results came.</summary>
    public static List<ProofVerificationResultData> Copies()
    {
        return
        [
            Copy(ProofResultWords.COMPARE, 112.48, 1_449_551_462, ProofResultWords.BWRAP),
            Copy(ProofResultWords.KERNEL, 84.613, 1_073_217_536, ProofResultWords.BWRAP),
            Copy(ProofResultWords.COMPARE, 115.2, 1_398_210_560, ProofResultWords.NONE),
            Copy(ProofResultWords.KERNEL, 80.07, 1_002_438_656, ProofResultWords.NONE)
        ];
    }

    /// <summary>What the PFR kit's run ran with.</summary>
    public static ProofProvenanceData Provenance()
    {
        return new ProofProvenanceData
        {
            Controller = CONTROLLER,
            Model = MODEL,
            Kernels =
            [
                new ProofKernelData { Name = ProofDocumentWords.KERNEL_LEAN, Version = LEAN, Program = ProofDocumentWords.PROGRAM_COMPARATOR },
                new ProofKernelData { Name = ProofDocumentWords.KERNEL_NANODA, Version = "0.4.17", Program = ProofDocumentWords.PROGRAM_NANODA }
            ],
            Sandboxes = [ProofResultWords.BWRAP, ProofResultWords.NONE],
            Manifest = new ProofDigestData { Sha256 = Digest("PFR manifest"), Bytes = 1_142 },
            Challenge = new ProofDigestData { Sha256 = Digest("PFR challenge document"), Bytes = 318 },
            Project = new ProofDigestData { Sha256 = Digest("PFR export blob"), Bytes = 80_948_380 }
        };
    }

    /// <summary>The PFR kit's ledger: the challenge's export and the full stage, every copy bound.</summary>
    public static ProofIntegrityData Ledger()
    {
        return new ProofIntegrityData
        {
            CopiesMade = 6,
            Compared = 3,
            Agreements = 3,
            ResultsBound = 6,
            FanOuts =
            [
                new ProofFanOutData { Round = ProofRunWords.MAIN, Packages = 1, Copies = 2, Selected = 1, Complete = 1 },
                new ProofFanOutData { Round = ProofRunWords.MAIN, Packages = 2, Copies = 2, Selected = 2, Complete = 2 }
            ]
        };
    }

    /// <summary>PFR's pre-check: its counts as the controller's reader counted them.</summary>
    public static ProofExportCheckData Precheck()
    {
        return new ProofExportCheckData
        {
            Verdict = ProofExportCodes.ACCEPTED,
            Lines = 8_787_577,
            Names = 392_061,
            Levels = 3_041,
            Expressions = 8_332_248,
            Constants = 62_656,
            Theorems = 46_923,
            LongestLine = 1_810,
            LargestLiteralDigits = 20,
            DeepestTerm = 354,
            DuplicatesChecked = true,
            AxiomsUsed = ["Classical.choice", "Quot.sound", "propext"]
        };
    }

    #endregion

    #region Tools

    private static ProofStepData Step(string step, List<string>? axioms = null)
    {
        return new ProofStepData
        {
            Step = step,
            Execution = ProofResultWords.COMPLETED,
            Outcome = ProofResultWords.ACCEPTED,
            SettledBy = ProofRunWords.COPIES,
            CopiesAsked = 2,
            CopiesCompleted = 2,
            MachinesAgreed = 2,
            Axioms = axioms ?? []
        };
    }

    private static ProofCertificateVerificationData Verification(string verification, string program, string kernel, string version, string message, double seconds, long peak,
        long memory, long wall)
    {
        return new ProofCertificateVerificationData
        {
            Verification = verification,
            Program = program,
            Kernel = kernel,
            Version = version,
            Ending = new ProofEndingData { ExitCode = 0, Message = message },
            Seconds = seconds,
            PeakBytes = peak,
            Caps = new ProofCapsData { MemoryBytes = memory, WallSeconds = wall },
            Sandboxes = [new ProofCountData { Name = ProofResultWords.BWRAP, Count = 1 }, new ProofCountData { Name = ProofResultWords.NONE, Count = 1 }]
        };
    }

    private static ProofVerificationResultData Copy(string verification, double seconds, long peak, string sandbox)
    {
        return new ProofVerificationResultData
        {
            Verification = verification,
            Execution = ProofResultWords.COMPLETED,
            Outcome = ProofResultWords.ACCEPTED,
            Seconds = seconds,
            PeakBytes = peak,
            Sandbox = sandbox
        };
    }

    /// <summary>The reader's re-check of the PFR kit: the recipe the controller derives from the run's inputs, with the kit's toolchains.</summary>
    private static ProofCertificateRecheckData Recheck()
    {
        var toolchains = CheckProfile().Lean.Archives.Select(archive => new ProofCertificateArchiveData { Lean = LEAN, Platform = archive.Platform, Url = archive.Url, Sha256 = archive.Sha256 })
            .OrderBy(archive => archive.Platform, StringComparer.Ordinal).ToList();
        return new ProofCertificateRecheckData
        {
            ComparatorConfig = new ProofCertificateComparatorData { ChallengeModule = "Challenge", SolutionModule = "Solution" },
            NanodaConfig = new ProofCertificateNanodaData { Threads = 4, Extensions = ["Nat", "String"] },
            Toolchains = toolchains,
            Recipe = ProofReplayRecipe.Steps(Inputs(), toolchains, Digest("PFR challenge export"), EXPORT_SHA256, new ProofCapsData { MemoryBytes = 3L << 30, WallSeconds = 725 },
                new ProofCapsData { MemoryBytes = 3L << 29, WallSeconds = 725 })
        };
    }

    /// <summary>The PFR kit's inputs as the run read them: its manifest in the export form, its challenge, the default options.</summary>
    internal static ProofReplayInputsData Inputs()
    {
        return new ProofReplayInputsData
        {
            Manifest = new ProofReplayManifestData
            {
                Form = ProofRunWords.EXPORT,
                Lean = LEAN,
                LeanGithash = LEAN_GITHASH,
                Mathlib = MATHLIB,
                Project = new ProofReplayManifestProjectData { Name = "PFR", Url = "https://github.com/teorth/pfr", Commit = PROJECT_COMMIT },
                Theorems = [THEOREM],
                Export = new ProofReplayManifestExportData
                {
                    BlobSha256 = Digest("PFR export blob"), BlobBytes = 80_948_380, Compression = ProofRunWords.ZSTD, Sha256 = EXPORT_SHA256, Bytes = EXPORT_BYTES,
                    Command = "lake env leanexport PFRPalomar.Solution -- " + THEOREM
                }
            },
            Challenge = new ProofChallengeData
            {
                Source = ProofRunWords.SUBMITTER,
                Modules = [new ProofChallengeModuleData { Name = "PFRPalomar.Challenge", Text = CHALLENGE, Sha256 = Digest(CHALLENGE) }],
                Theorems = [THEOREM],
                Sha256 = Digest("PFR challenge document")
            }
        };
    }

    #endregion
}
