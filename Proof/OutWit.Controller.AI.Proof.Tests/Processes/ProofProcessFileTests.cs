using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// A program's standard output written into a file by the runner: byte for byte, carriage
/// returns and all, with the SHA-256 of what was taken; past the bound drained and counted, not
/// written; a file that cannot be made recorded, and the program drained to its end all the same.
/// </summary>
[TestFixture]
public sealed class ProofProcessFileTests
{
    #region Fields

    private string m_folder = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), "proof-file-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(m_folder);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(m_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    #endregion

    #region File Tests

    [Test]
    public void TheOutputIsWrittenByteForByteWithItsDigestTest()
    {
        var path = Path.Combine(m_folder, "out.ndjson");
        using var file = new ProofProcessFile(path, 1 << 20);

        var result = ProofProcessRunner.Run(Echo(), file);
        var expected = Encoding.ASCII.GetBytes("abc\r\n");

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(expected), "the carriage return is kept: the bytes are not lines");
            Assert.That(file.Sha256, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(expected))));
            Assert.That(file.Bytes, Is.EqualTo(5));
            Assert.That(result.OutputBytes, Is.EqualTo(5));
            Assert.That(file.WriteFailed, Is.False);
        });
    }

    [Test]
    public void PastItsBoundTheOutputIsDrainedAndNotWrittenTest()
    {
        var path = Path.Combine(m_folder, "out.ndjson");
        using var file = new ProofProcessFile(path, 2);

        var result = ProofProcessRunner.Run(Echo(), file);

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo("ab"u8.ToArray()));
            Assert.That(file.Sha256, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData("ab"u8.ToArray()))));
            Assert.That(file.Dropped, Is.EqualTo(3));
            Assert.That(result.OutputDropped, Is.EqualTo(3));
        });
    }

    [Test]
    public void AFileThatCannotBeMadeIsRecordedAndTheProgramDrainedTest()
    {
        using var file = new ProofProcessFile(Path.Combine(m_folder, "missing", "out.ndjson"), 1 << 20);

        var result = ProofProcessRunner.Run(Echo(), file);

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(file.WriteFailed, Is.True);
            Assert.That(file.Bytes, Is.EqualTo(5));
            Assert.That(file.ThrowIfDiskFull, Throws.Nothing, "a folder that is not there is no full disk");
        });
    }

    [Test]
    public void AFullDiskIsThrownAndNoAnswerOfTheProgramsTest()
    {
        // Linux has a file that is always full; what the other systems say of a full disk is held by the profile's tests.
        if (!OperatingSystem.IsLinux())
        {
            Assert.That(ProofProfileException.IsDiskFull(new IOException("full", unchecked((int)0x80070070))), Is.EqualTo(OperatingSystem.IsWindows()));
            return;
        }

        using var file = new ProofProcessFile("/dev/full", 1 << 20);
        var result = ProofProcessRunner.Run(Echo(), file);

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited), "the program is drained to its end");
            Assert.That(file.WriteFailed, Is.True);
            Assert.That(file.ThrowIfDiskFull, Throws.InstanceOf<IOException>());
        });
    }

    #endregion

    #region Tools

    private ProofProcessRequest Echo()
    {
        return ProofProcessPrograms.Shell("echo abc", "printf 'abc\\r\\n'", TimeSpan.FromSeconds(30), m_folder);
    }

    #endregion
}
