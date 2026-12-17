using System.Text.Json;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The toolchain's programs in place of Lean's, for the small profile of the tests: it unpacks the
/// packed files of <see cref="ProofProfileSample"/>, writes the module the pins name, and makes a
/// program of the sources' digest. It counts what it was asked for, and fails where a test says so.
/// </summary>
internal sealed class ProofProfileToolsFake : IProofProfileTools
{
    #region Fields

    private readonly byte[] m_module;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the programs.
    /// </summary>
    /// <param name="sample">The profile they are for.</param>
    public ProofProfileToolsFake(ProofProfileSample sample)
    {
        m_module = sample.Module;
    }

    #endregion

    #region IProofProfileTools

    /// <inheritdoc />
    public ProofProfileToolRun Unpack(ProofLeanSetup toolchain, string folder, IReadOnlyList<string> packed, CancellationToken token)
    {
        Unpacks++;
        if (Before?.Invoke(nameof(Unpack), token) is { } failure)
            return new ProofProfileToolRun { Failure = failure, IsDiskFull = ProofProfileDisk.IsFull(failure) };

        Assert.That(File.Exists(Path.Combine(toolchain.Bin, "lean")), Is.True, "the toolchain is in its place before its programs run");
        foreach (var name in packed)
        {
            var files = JsonSerializer.Deserialize<Dictionary<string, byte[]>>(File.ReadAllBytes(Path.Combine(folder, name)))!;
            foreach (var (path, bytes) in files)
            {
                var target = Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target, bytes);
            }
        }

        return new ProofProfileToolRun { Seconds = 0.1, PeakMemory = 1 << 20 };
    }

    /// <inheritdoc />
    public ProofProfileToolRun BuildModule(ProofLeanSetup toolchain, string folder, CancellationToken token)
    {
        Modules++;
        if (Before?.Invoke(nameof(BuildModule), token) is { } failure)
            return new ProofProfileToolRun { Failure = failure };

        File.WriteAllText(Path.Combine(folder, ProofLangPrelude.MODULE + ".lean"), ProofLeanPrelude.Source());
        File.WriteAllBytes(Path.Combine(folder, ProofLangPrelude.MODULE + ".olean"), m_module);
        return new ProofProfileToolRun { Seconds = 0.1 };
    }

    /// <inheritdoc />
    public ProofProfileToolRun BuildLoop(ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token)
    {
        Loops++;
        if (Before?.Invoke(nameof(BuildLoop), token) is { } failure)
            return new ProofProfileToolRun { Failure = failure };

        File.WriteAllText(Path.Combine(home, "left behind"), "by the build");
        File.WriteAllText(program, "built from " + ProofProfileList.Of(source, null, token).Sha256);
        return new ProofProfileToolRun { Seconds = 0.1 };
    }

    /// <inheritdoc />
    public ProofProfileToolRun BuildWhich(ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token)
    {
        Whiches++;
        if (Before?.Invoke(nameof(BuildWhich), token) is { } failure)
            return new ProofProfileToolRun { Failure = failure };

        File.WriteAllText(program, "built from " + ProofProfileList.Of(source, null, token).Sha256);
        return new ProofProfileToolRun { Seconds = 0.1 };
    }

    /// <inheritdoc />
    public ProofProfileToolRun BuildStatementCheck(ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token)
    {
        Checks++;
        if (Before?.Invoke(nameof(BuildStatementCheck), token) is { } failure)
            return new ProofProfileToolRun { Failure = failure };

        File.WriteAllText(program, "checks, built from " + ProofProfileList.Of(source, null, token).Sha256);
        return new ProofProfileToolRun { Seconds = 0.1 };
    }

    #endregion

    #region Properties

    /// <summary>Called before each program: the words of its failure, or null to let it run.</summary>
    public Func<string, CancellationToken, string?>? Before { get; set; }

    /// <summary>How many batches were unpacked.</summary>
    public int Unpacks { get; private set; }

    /// <summary>How often the module was built.</summary>
    public int Modules { get; private set; }

    /// <summary>How often the loop was built.</summary>
    public int Loops { get; private set; }

    /// <summary>How often the program that answers the comparator was built.</summary>
    public int Whiches { get; private set; }

    /// <summary>How often the program of the statement check was built.</summary>
    public int Checks { get; private set; }

    #endregion
}
