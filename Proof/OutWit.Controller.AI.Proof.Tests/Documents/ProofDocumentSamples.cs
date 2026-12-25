using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The data of the documents' examples and of the writers' tests: a small check run (an accepted,
/// confirmed item; a refused one; two rejections and an axiom refused, which the
/// re-checks agreed with), the check profile, and what the controller states for the capabilities. Values a kit
/// or the profile pins in this repository are theirs (PFR's export, Lean's release archives, the check profile's
/// asset, Mathlib's commit); every other digest is the SHA-256 of a label, made for the example.
/// </summary>
internal static class ProofDocumentSamples
{
    #region Constants

    public const string CONTROLLER = "1.0.11";
    public const string MODEL = "1.1.0";
    public const string LEAN = "4.36.0";
    public const string LEAN_GITHASH = "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9";
    public const string MATHLIB = "fc4f59e577feb1a4956671bc04ac18aaaf8cd842";
    public const string LEAN_LINUX_SHA256 = "2b7ab1ed8b92d2e6abfaf41344823b510064dbc9c0260cac73eb496ab2dea6eb";

    private static readonly string[] STANDARD = ["Classical.choice", "Quot.sound", "propext"];

    #endregion

    #region Functions

    /// <summary>The SHA-256 of a label: a digest made for an example.</summary>
    public static string Digest(string label)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(label)));
    }

    /// <summary>The items of the check run, as the set's lines a lab writes.</summary>
    public static IReadOnlyList<string> ItemLines()
    {
        return
        [
            """{"id":"numina-04217","challenge":"theorem numina_04217 (x : \u211d) (h : 2 * x + 3 = 7) : x = 2 := by sorry","solution":"by linarith","open":["Real"]}""",
            """{"id":"evil-eval","challenge":"theorem evil (n : \u2115) : n = n := by sorry","solution":"#eval 1"}""",
            """{"id":"minif2f-amc12a-2002-p6","challenge":"theorem amc12a_2002_p6 (n : \u2115) (h\u2080 : 0 < n) : \u2203 m, m > n \u2227 \u2203 p, m * p \u2264 m + p := by sorry","solution":"by\n  linarith","tags":"minif2f/test"}""",
            """{"id":"numina-11208","challenge":"theorem numina_11208 : (2 : \u2115) ^ 4096 % 7 = 2 := by sorry","solution":"by decide"}""",
            """{"id":"native-gcd","challenge":"theorem native_gcd : Nat.gcd 1071 462 = 21 := by sorry","solution":"by native_decide"}"""
        ];
    }

    /// <summary>The item set's bytes: the lines, each with its line feed.</summary>
    public static byte[] ItemSet()
    {
        return Encoding.UTF8.GetBytes(string.Concat(ItemLines().Select(line => line + "\n")));
    }

    /// <summary>The check run's options: the defaults.</summary>
    public static ProofCheckOptionsData CheckOptions()
    {
        return new ProofCheckOptionsData();
    }

    /// <summary>The rows of the check run, in the set's order.</summary>
    public static List<ProofResultsRowData> CheckRows()
    {
        return
        [
            new ProofResultsRowData
            {
                Index = 0,
                Id = "numina-04217",
                Sample = ProofSample.RECHECK_ACCEPTED,
                State = new ProofRowStateData
                {
                    Status = ProofRunWords.OK,
                    First = Answer(ProofResultWords.ACCEPTED, ProofResultWords.POOL),
                    Recheck = Answer(ProofResultWords.ACCEPTED, ProofResultWords.POOL, 2),
                    Confirmation = new ProofRowConfirmationData { Result = ProofRunWords.CONFIRMED, SettledBy = ProofRunWords.COPIES, Copies = 2, Machines = 2 },
                    Expected = ProofRunWords.NONE,
                    Binding = ProofRunWords.BOUND
                },
                Answer = Row(0, "numina-04217", ProofResultWords.ACCEPTED, ProofResultWords.POOL, [.. STANDARD], 48_213, Digest("numina-04217 export"))
            },
            new ProofResultsRowData
            {
                Index = 1,
                Id = "evil-eval",
                State = new ProofRowStateData { Status = ProofRunWords.REFUSED, Code = "command_not_allowed", Expected = ProofRunWords.NONE },
                Refusal = new ProofRefusalData
                {
                    Row = 2, Id = "evil-eval", Field = ProofDocumentWords.FIELD_SOLUTION, Line = 1, Construct = "#eval", Code = "command_not_allowed",
                    Reason = "This is a command of a hash sign, which runs while Lean reads the text. A text holds none."
                }
            },
            new ProofResultsRowData
            {
                Index = 2,
                Id = "minif2f-amc12a-2002-p6",
                Tags = "minif2f/test",
                Sample = ProofSample.RECHECK,
                State = new ProofRowStateData
                {
                    Status = ProofRunWords.OK,
                    First = Answer(ProofResultWords.REJECTED, ProofResultWords.FRESH),
                    Recheck = Answer(ProofResultWords.REJECTED, ProofResultWords.FRESH, 2),
                    Expected = ProofRunWords.NONE,
                    Binding = ProofRunWords.BOUND
                },
                Answer = Rejected()
            },
            new ProofResultsRowData
            {
                Index = 3,
                Id = "numina-11208",
                Sample = ProofSample.RECHECK,
                State = new ProofRowStateData
                {
                    Status = ProofRunWords.OK,
                    First = Answer(ProofResultWords.REJECTED, ProofResultWords.POOL),
                    Recheck = Answer(ProofResultWords.REJECTED, ProofResultWords.POOL, 2),
                    Expected = ProofRunWords.NONE,
                    Binding = ProofRunWords.BOUND
                },
                Answer = TooDeep()
            },
            new ProofResultsRowData
            {
                Index = 4,
                Id = "native-gcd",
                Sample = ProofSample.RECHECK,
                State = new ProofRowStateData
                {
                    Status = ProofRunWords.OK,
                    First = Answer(ProofResultWords.AXIOMS_REFUSED, ProofResultWords.POOL),
                    Recheck = Answer(ProofResultWords.AXIOMS_REFUSED, ProofResultWords.POOL, 2),
                    Expected = ProofRunWords.NONE,
                    Binding = ProofRunWords.BOUND
                },
                Answer = Row(4, "native-gcd", ProofResultWords.AXIOMS_REFUSED, ProofResultWords.POOL, ["Lean.ofReduceBool", "Lean.trustCompiler", .. STANDARD], 1_204, null)
            }
        ];
    }

    /// <summary>What the check run ran with: the set as it was read.</summary>
    public static ProofProvenanceData CheckProvenance()
    {
        var set = ItemSet();
        return new ProofProvenanceData
        {
            Controller = CONTROLLER,
            Model = MODEL,
            Kernels = [new ProofKernelData { Name = ProofDocumentWords.KERNEL_LEAN, Version = LEAN, Program = ProofDocumentWords.PROGRAM_COMPARATOR }],
            Sandboxes = [ProofResultWords.NONE],
            BytesRead = set.Length,
            BytesReadSha256 = Convert.ToHexStringLower(SHA256.HashData(set)),
            Rows = ItemLines().Count
        };
    }

    /// <summary>The check run's samples and the bytes it moved.</summary>
    public static ProofCheckRunData CheckRun()
    {
        return new ProofCheckRunData { SampleSeed = Digest("numina sample seed"), PackageBytes = 3_712, ResultBytes = 4_981, UploadedBytes = 26_800_000, DownloadedBytes = 20_000_000 };
    }

    /// <summary>The check run's ledger: the four taken items, their re-checks, and the challenge's export and the confirmation of the accepted item, each answered by every machine that was asked.</summary>
    public static ProofIntegrityData CheckLedger()
    {
        return new ProofIntegrityData
        {
            CopiesMade = 16,
            Compared = 6,
            Agreements = 6,
            ResultsBound = 7,

            // Every fan-out of a run, as the controller goes through them: the first ones sent a package each, the second ones had nothing to send.
            FanOuts = [.. ProofFanOut.ALL.Select(fanOut => FanOut(fanOut.Round, fanOut.Copies, fanOut.Round == ProofRunWords.MAIN ? 1 : 0))]
        };
    }

    /// <summary>The check profile, pinned in the controller: Lean 4.36.0 and Mathlib v4.36.0.</summary>
    public static ProofProfileData CheckProfile()
    {
        return new ProofProfileData
        {
            Id = ProofCheckOptionsRules.DEFAULT_PROFILE,
            Lean = new ProofProfileLeanData
            {
                Version = LEAN,
                Githash = LEAN_GITHASH,
                Archives =
                [
                    Archive(ProofDocumentWords.WIN_X64), Archive(ProofDocumentWords.LINUX_X64), Archive(ProofDocumentWords.OSX_ARM64)
                ]
            },
            Mathlib = new ProofProfileMathlibData { Commit = MATHLIB, Tag = "v4.36.0" },
            Cache = new ProofProfileCacheData
            {
                Endpoint = "https://cache.mathlib.org",
                Container = "mathlib4",
                Files = 3,
                Bytes = 1_574_000,
                Ltar =
                [
                    new ProofProfileLtarData { Key = "13377230713216412393", Sha256 = Digest("ltar 1"), Bytes = 1_049_000 },
                    new ProofProfileLtarData { Key = "2271624935741298153", Sha256 = Digest("ltar 2"), Bytes = 361_000 },
                    new ProofProfileLtarData { Key = "8840017741256011220", Sha256 = Digest("ltar 3"), Bytes = 164_000 }
                ]
            },
            Asset = new ProofProfileAssetData { Url = ProofProfilePins.Library.Archive.Url, Sha256 = ProofProfilePins.Library.Archive.Sha256, Bytes = ProofProfilePins.Library.Archive.Bytes },
            Environment = new ProofProfileEnvironmentData
            {
                Files = ProofProfilePins.Library.Tree.Files,
                Bytes = ProofProfilePins.Library.Tree.Bytes,
                ManifestSha256 = ProofProfilePins.MANIFEST_SHA256,
                ByKind =
                [
                    new ProofProfileKindData { Kind = ProofDocumentWords.OLEAN, Sha256 = Digest("olean") },
                    new ProofProfileKindData { Kind = ProofDocumentWords.OLEAN_SERVER, Sha256 = Digest("olean.server") },
                    new ProofProfileKindData { Kind = ProofDocumentWords.OLEAN_PRIVATE, Sha256 = Digest("olean.private") },
                    new ProofProfileKindData { Kind = ProofDocumentWords.IR, Sha256 = Digest("ir") }
                ]
            },
            MachinesAgreed = 2,
            ReproducedFromSource = true
        };
    }

    /// <summary>What the controller states for the capabilities document.</summary>
    public static ProofCapabilitiesData Capabilities()
    {
        return new ProofCapabilitiesData
        {
            Controller = CONTROLLER,
            Model = MODEL,
            Profile = CheckProfile(),
            Kernels =
            [
                new ProofKernelData { Name = ProofDocumentWords.KERNEL_LEAN, Version = LEAN, Program = ProofDocumentWords.PROGRAM_COMPARATOR, Verification = ProofResultWords.COMPARE, Threads = 1 },
                new ProofKernelData { Name = ProofDocumentWords.KERNEL_NANODA, Version = "0.4.17", Program = ProofDocumentWords.PROGRAM_NANODA, Verification = ProofResultWords.KERNEL, Threads = 4 }
            ],
            Caps = new ProofCapsRuleData
            {
                CompareFloorBytes = 3L << 30,
                CompareBytesPerGb = 2_630_667_469,
                KernelFloorBytes = 3L << 29,
                KernelBytesPerGb = 3_049_426_781,
                WallBaseSeconds = 300,
                WallPerGbSeconds = 900,
                WindowsFreeCommitFloorBytes = 8L << 30
            },
            Nodes =
            [
                new ProofNodeNeedData { Activity = "Proof.Check", MemoryBytes = 16L << 30 },
                new ProofNodeNeedData { Activity = "Proof.Compare", MemoryBytes = 4L << 30 },
                new ProofNodeNeedData { Activity = "Proof.Kernel", MemoryBytes = 4L << 30 }
            ]
        };
    }

    #endregion

    #region Tools

    /// <summary>A settled answer of as many machines as copies.</summary>
    public static ProofRowAnswerData Answer(string verdict, string path, int copies = 1)
    {
        return new ProofRowAnswerData { Verdict = verdict, Execution = ProofResultWords.COMPLETED, Path = path, Copies = copies, Machines = copies };
    }

    private static ProofFanOutData FanOut(string round, int copies, int packages)
    {
        return new ProofFanOutData { Round = round, Copies = copies, Packages = packages, Selected = packages, Complete = packages };
    }

    private static ProofResultData Row(int index, string id, string verdict, string path, List<string> axioms, long? heartbeats, string? export)
    {
        return new ProofResultData
        {
            Index = index,
            Id = id,
            Status = ProofRunWords.OK,
            Verdict = verdict,
            Execution = ProofResultWords.COMPLETED,
            Path = path,
            Axioms = axioms,
            Heartbeats = heartbeats,
            ExportSha256 = export,
            ExportBytes = export is null ? null : 2_412_331
        };
    }

    /// <summary>The node's row of a rejected item, as the contract's example has it.</summary>
    public static ProofResultData Rejected()
    {
        var row = Row(2, "minif2f-amc12a-2002-p6", ProofResultWords.REJECTED, ProofResultWords.FRESH, [], 121_044, null);
        row.Error = new ProofErrorData { Line = 2, Column = 2, Message = "linarith failed to find a contradiction" };
        row.ErrorKind = ProofResultWords.TACTIC_FAILED;
        row.Errors = 1;
        return row;
    }

    /// <summary>The node's row of an item whose <c>decide</c> goes past Lean's recursion depth long before its budget: the verdict, the error and the heartbeats as a run on machines gave them.</summary>
    private static ProofResultData TooDeep()
    {
        var row = Row(3, "numina-11208", ProofResultWords.REJECTED, ProofResultWords.POOL, [], 115, null);
        row.Error = new ProofErrorData { Line = 1, Column = 3, Message = "maximum recursion depth has been reached" };
        row.ErrorKind = ProofResultWords.OTHER;
        row.Errors = 1;
        return row;
    }

    /// <summary>The official Lean release of a platform, as the controller pins it.</summary>
    private static ProofProfileArchiveData Archive(string platform)
    {
        var archive = ProofProfilePins.Toolchain(platform)!.Archive;
        return new ProofProfileArchiveData { Platform = platform, Url = archive.Url, Sha256 = archive.Sha256, Bytes = archive.Bytes };
    }

    #endregion
}
