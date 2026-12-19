using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Runs of the pre-check as the tests make them, and what holds of every verdict whatever the
/// export was: a word of the contract, a reason that is one short plain line, counts only when
/// accepted, the digest of the bytes when they were read whole.
/// </summary>
internal static class ProofExportRuns
{
    #region Constants

    /// <summary>The most characters of a refusal's reason: a sentence and one token of 64.</summary>
    public const int REASON_CHARACTERS = 240;

    #endregion

    #region Functions

    /// <summary>What a test expects of an export a builder wrote: the builder's Lean build, the export's size, the named theorems.</summary>
    /// <param name="bytes">The export.</param>
    /// <param name="theorems">The theorems it must declare.</param>
    /// <returns>The expectations.</returns>
    public static ProofExportExpectations Expect(byte[] bytes, params string[] theorems)
    {
        return new ProofExportExpectations { Lean = ProofExportBuilder.LEAN, LeanGithash = ProofExportBuilder.GITHASH, Theorems = theorems, Bytes = bytes.Length };
    }

    /// <summary>Checks an export that is not compressed, and holds the verdict to what every verdict keeps.</summary>
    /// <param name="bytes">The export.</param>
    /// <param name="expectations">What it is held to; null: <see cref="Expect"/> without theorems.</param>
    /// <param name="limits">The limits; null: the ceilings.</param>
    /// <returns>The verdict.</returns>
    public static ProofExportCheckData Check(byte[] bytes, ProofExportExpectations? expectations = null, ProofExportLimits? limits = null)
    {
        var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes), expectations ?? Expect(bytes), limits);
        Hold(verdict);
        HoldPlainDigest(verdict, bytes, limits ?? ProofExportLimits.Default);
        return verdict;
    }

    /// <summary>Checks the export a builder wrote.</summary>
    /// <param name="export">The builder.</param>
    /// <param name="theorems">The theorems the export must declare.</param>
    /// <returns>The verdict.</returns>
    public static ProofExportCheckData Check(ProofExportBuilder export, params string[] theorems)
    {
        var bytes = export.ToBytes();
        return Check(bytes, Expect(bytes, theorems));
    }

    /// <summary>Holds a verdict to be the refusal expected.</summary>
    /// <param name="verdict">The verdict.</param>
    /// <param name="code">The code.</param>
    /// <param name="line">The line.</param>
    public static void Refused(ProofExportCheckData verdict, string code, long line)
    {
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Verdict, Is.EqualTo(code), verdict.Reason);
            Assert.That(verdict.Line, Is.EqualTo(line), verdict.Reason);
            Assert.That(verdict.IsAccepted, Is.False);
        });
    }

    /// <summary>Holds a verdict to be an acceptance.</summary>
    /// <param name="verdict">The verdict.</param>
    public static void Accepted(ProofExportCheckData verdict)
    {
        Assert.That(verdict.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED), $"line {verdict.Line}: {verdict.Reason}");
    }

    /// <summary>What holds of every verdict.</summary>
    /// <param name="verdict">The verdict.</param>
    public static void Hold(ProofExportCheckData verdict)
    {
        if (verdict.IsAccepted)
        {
            Assert.Multiple(() =>
            {
                Assert.That(verdict.Reason, Is.Empty);
                Assert.That(verdict.Line, Is.Zero);
                Assert.That(verdict.Lines, Is.GreaterThanOrEqualTo(1));
                Assert.That(verdict.Names, Is.GreaterThanOrEqualTo(1));
                Assert.That(verdict.Levels, Is.GreaterThanOrEqualTo(1));
                Assert.That(verdict.Sha256, Does.Match("^[0-9a-f]{64}$"));
            });
            return;
        }

        Assert.Multiple(() =>
        {
            Assert.That(ProofExportCodes.All, Does.Contain(verdict.Verdict), "a refusal has a code of the contract");
            Assert.That(verdict.Line, Is.GreaterThanOrEqualTo(0));
            HoldReason(verdict.Reason);
            Assert.That(new[] { verdict.Lines, verdict.Names, verdict.Levels, verdict.Expressions, verdict.Constants, verdict.Theorems, verdict.LongestLine, verdict.LargestLiteralDigits, verdict.DeepestTerm },
                Is.All.Zero, "a refusal carries no counts");
            Assert.That(verdict.DuplicatesChecked, Is.False);
        });
    }

    /// <summary>What holds of every reason: a sentence on one plain line, of bounded length.</summary>
    /// <param name="reason">The reason.</param>
    public static void HoldReason(string reason)
    {
        Assert.That(reason, Is.Not.Empty);
        Assert.That(reason.Length, Is.LessThanOrEqualTo(REASON_CHARACTERS), reason);
        Assert.That(reason.Any(character => character < 0x20 || character is >= (char)0x7F and <= (char)0x9F || character == (char)0x2028 || character == (char)0x2029), Is.False,
            "a reason holds no control character and no line break");
    }

    /// <summary>The SHA-256 of bytes, as the verdict writes one.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>64 lower-case hexadecimal digits.</returns>
    public static string Sha256(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private static void HoldPlainDigest(ProofExportCheckData verdict, byte[] bytes, ProofExportLimits limits)
    {
        Assert.Multiple(() =>
        {
            Assert.That(verdict.BlobSha256, Is.Empty, "an export that came plain has no compressed form");
            Assert.That(verdict.BlobBytes, Is.Zero);
            if (bytes.LongLength <= limits.MaxBytes)
            {
                Assert.That(verdict.Sha256, Is.EqualTo(Sha256(bytes)), "a plain export is read to its end, refused or not");
                Assert.That(verdict.Bytes, Is.EqualTo(bytes.LongLength));
            }
            else
            {
                Assert.That(verdict.Sha256, Is.Empty, "nothing past the ceiling is read");
                Assert.That(verdict.Bytes, Is.Zero);
            }
        });
    }

    #endregion
}
