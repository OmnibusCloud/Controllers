using System.Security.Cryptography;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Confirm;

/// <summary>
/// A confirmation without Lean: a folder of its own with an empty toolchain, a folder of tools, the
/// candidate's export (the small sample export, declaring <c>sum_true</c>), a challenge's export,
/// and the stand-in of the comparator (<c>Confirm/fake_comparator.py</c>, run by the machine's
/// Python in lake's place), which it is told what to print by a file of orders; what the stand-in
/// was given is read back.
/// </summary>
internal sealed class ProofConfirmFake : IDisposable
{
    #region Constants

    /// <summary>A theorem the candidate's export declares.</summary>
    public const string THEOREM = "sum_true";

    /// <summary>The challenge key of the fake's confirmations.</summary>
    public const string CHALLENGE_KEY = "9a41d7c0e6f5a4b3c2d1e0f9a8b7c6d5e4f3a2b1c0d9e8f7a6b5c4d3e2f1a0b9";

    private const string SCRIPT = "fake_comparator.py";
    private const string ORDERS = "fake_comparator.json";
    private const string ARGUMENTS = "fake_comparator_args.json";
    private const string ENVIRONMENT = "fake_comparator_env.json";
    private const string CONFIGURATION = "fake_comparator_config.json";

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the folders, the exports and the setup. Ignores the calling test when the machine has
    /// no Python (fails it on the build server).
    /// </summary>
    public ProofConfirmFake()
    {
        var python = ProofPoolFake.Python();
        if (python == null)
        {
            const string MESSAGE = "No Python is on this machine's path: the tests of a confirmation run the stand-in of the comparator with it.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(MESSAGE);

            Assert.Ignore(MESSAGE);
        }

        Folder = Path.Combine(Path.GetTempPath(), "proof-confirm-" + Guid.NewGuid().ToString("N"));
        var root = Path.Combine(Folder, "toolchain");
        Directory.CreateDirectory(Path.Combine(root, "bin"));
        Tools = Path.Combine(Folder, "tools");
        Directory.CreateDirectory(Tools);
        WorkFolder = Path.Combine(Folder, "confirm");
        Directory.CreateDirectory(WorkFolder);

        SolutionBytes = ProofExportSample.Base().Export.ToBytes();
        SolutionPath = Path.Combine(Folder, "solution.ndjson");
        File.WriteAllBytes(SolutionPath, SolutionBytes);
        ChallengeBytes = [.. SolutionBytes.Take(SolutionBytes.Length / 2)];
        ChallengePath = Path.Combine(Folder, "challenge.ndjson");
        File.WriteAllBytes(ChallengePath, ChallengeBytes);

        Setup = new ProofLeanSetup
        {
            Root = root,
            Comparator = python!,
            ComparatorArguments = ["-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Confirm", SCRIPT)],
            Tools = [Tools]
        };
    }

    #endregion

    #region Functions

    /// <summary>
    /// A confirmation of the fake's exports under a policy, with the records the exports keep
    /// unless others are given.
    /// </summary>
    /// <param name="policy">The policy; null: the standard one.</param>
    /// <param name="solution">The candidate's export as its row states it; null: as it is.</param>
    /// <param name="challenge">The challenge's export as its maker stated it; null: as it is.</param>
    /// <param name="exportKey">The key the challenge's export was made for; null: this challenge under this policy.</param>
    /// <param name="theorem">The theorem.</param>
    /// <returns>The request.</returns>
    public ProofConfirmRequest Request(ProofConfirmPolicy? policy = null, ProofConfirmExport? solution = null, ProofConfirmExport? challenge = null, string? exportKey = null,
        string theorem = THEOREM)
    {
        policy ??= ProofConfirmPolicy.STANDARD;
        return new ProofConfirmRequest
        {
            Folder = WorkFolder,
            Theorem = theorem,
            ChallengeKey = CHALLENGE_KEY,
            Policy = policy,
            Solution = solution ?? Export(SolutionPath, SolutionBytes),
            Challenge = challenge ?? Export(ChallengePath, ChallengeBytes),
            ChallengeExportKey = exportKey ?? policy.ChallengeExportKey(CHALLENGE_KEY)
        };
    }

    /// <summary>An export's record as its bytes give it.</summary>
    /// <param name="path">The file.</param>
    /// <param name="bytes">The bytes the record is made of.</param>
    /// <returns>The record.</returns>
    public static ProofConfirmExport Export(string path, byte[] bytes)
    {
        return new ProofConfirmExport { Path = path, Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)), Bytes = bytes.LongLength };
    }

    /// <summary>Tells the stand-in what to print and how to end.</summary>
    /// <param name="output">The lines of standard output.</param>
    /// <param name="errors">The text of standard error.</param>
    /// <param name="exit">The exit code.</param>
    public void Orders(IEnumerable<string> output, string errors, int exit)
    {
        var orders = new Dictionary<string, object> { ["stdout"] = output.ToList(), ["stderr"] = errors, ["exit"] = exit };
        File.WriteAllText(Path.Combine(WorkFolder, ORDERS), JsonSerializer.Serialize(orders));
    }

    /// <summary>Tells the stand-in to end as a fixture of the comparator's real endings says.</summary>
    /// <param name="name">The fixture's name.</param>
    public void Orders(string name)
    {
        var fixture = ProofConfirmFixture.Read(name);
        Orders(fixture.Output, fixture.Errors + "\n", fixture.ExitCode ?? 1);
    }

    /// <summary>The arguments the stand-in was given behind its own script.</summary>
    /// <returns>The arguments.</returns>
    public IReadOnlyList<string> Arguments()
    {
        return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(Path.Combine(WorkFolder, ARGUMENTS)))!;
    }

    /// <summary>The environment the stand-in ran with.</summary>
    /// <returns>The variables.</returns>
    public IReadOnlyDictionary<string, string> Environment()
    {
        return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(WorkFolder, ENVIRONMENT)))!;
    }

    /// <summary>The configuration the stand-in was named, as it read it.</summary>
    /// <returns>The configuration's root.</returns>
    public JsonElement Configuration()
    {
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(WorkFolder, CONFIGURATION))).RootElement.Clone();
    }

    /// <summary>Removes the folders. Never throws.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    #endregion

    #region Properties

    /// <summary>The fake's own folder.</summary>
    public string Folder { get; }

    /// <summary>The confirmation's folder: the orders, the configuration, and what the stand-in left.</summary>
    public string WorkFolder { get; }

    /// <summary>The folder of tools on the comparator's path.</summary>
    public string Tools { get; }

    /// <summary>The candidate's export.</summary>
    public string SolutionPath { get; }

    /// <summary>The candidate's export's bytes.</summary>
    public byte[] SolutionBytes { get; }

    /// <summary>The challenge's export.</summary>
    public string ChallengePath { get; }

    /// <summary>The challenge's export's bytes.</summary>
    public byte[] ChallengeBytes { get; }

    /// <summary>The setup whose comparator is the stand-in.</summary>
    public ProofLeanSetup Setup { get; }

    /// <summary>Whether the stand-in ran.</summary>
    public bool Ran => File.Exists(Path.Combine(WorkFolder, ARGUMENTS));

    #endregion
}
