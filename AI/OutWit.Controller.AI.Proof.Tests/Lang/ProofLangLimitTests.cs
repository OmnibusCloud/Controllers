using System.Diagnostics;
using System.Text;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The size of a text: taken at its bound, refused one byte past it, counted in bytes of UTF-8
/// and found before anything of the text is read; and the time the layer takes, which is linear
/// in the text whatever the text is made of.
/// </summary>
[TestFixture]
public sealed class ProofLangLimitTests
{
    #region Constants

    private const string HEAD = "theorem foo (n : Nat) : n + 0 = n := by simp -- ";

    /// <summary>How much of a text of the largest size is read as a challenge: within a challenge's bound whatever its characters are.</summary>
    private const int CHALLENGE_CHARACTERS = 8_000;

    #endregion

    #region Size Tests

    [Test]
    public void ATextIsTakenAtItsBoundAndRefusedOneByteBeyondTest()
    {
        var challenge = ProofLangRuns.Challenge().Value!;
        const string statement = "theorem a : True := sorry -- ";

        Assert.Multiple(() =>
        {
            Assert.That(ProofLangSanitizer.Challenge(Fill(ProofLangRuns.CHALLENGE + " -- ", ProofLangLimits.CHALLENGE_BYTES)).IsAccepted, Is.True);
            Refused(ProofLangSanitizer.Challenge(Fill(ProofLangRuns.CHALLENGE + " -- ", ProofLangLimits.CHALLENGE_BYTES + 1)), ProofLangLimits.CHALLENGE_BYTES);

            Assert.That(ProofLangSanitizer.Solution(challenge, Fill(HEAD, ProofLangLimits.SOLUTION_BYTES)).IsAccepted, Is.True);
            Refused(ProofLangSanitizer.Solution(challenge, Fill(HEAD, ProofLangLimits.SOLUTION_BYTES + 1)), ProofLangLimits.SOLUTION_BYTES);

            Assert.That(ProofLangSanitizer.Module(Fill(statement, ProofLangLimits.MODULE_BYTES), []).IsAccepted, Is.True);
            Refused(ProofLangSanitizer.Module(Fill(statement, ProofLangLimits.MODULE_BYTES + 1), []), ProofLangLimits.MODULE_BYTES);

            Assert.That(ProofLangLimits.CHALLENGE_BYTES, Is.EqualTo(16_384));
            Assert.That(ProofLangLimits.SOLUTION_BYTES, Is.EqualTo(65_536));
            Assert.That(ProofLangLimits.MODULE_BYTES, Is.EqualTo(65_536));
        });
    }

    [Test]
    public void TheSizeIsCountedInBytesOfUtf8Test()
    {
        var challenge = ProofLangRuns.Challenge().Value!;
        var limits = new ProofLangLimits { MaxSolutionBytes = 64 };
        var greek = HEAD + new string('\u03b1', (64 - HEAD.Length) / 2);
        var pairs = HEAD + string.Concat(Enumerable.Repeat("\ud83d\ude00", (64 - HEAD.Length) / 4));

        Assert.Multiple(() =>
        {
            Assert.That(Encoding.UTF8.GetByteCount(greek), Is.EqualTo(64));
            Assert.That(ProofLangSanitizer.Solution(challenge, greek, limits).IsAccepted, Is.True, "two bytes a letter: at the bound");
            Refused(ProofLangSanitizer.Solution(challenge, greek + "\u03b1", limits), 64);
            Assert.That(ProofLangSanitizer.Solution(challenge, pairs, limits).IsAccepted, Is.True, "four bytes a pair");
            Refused(ProofLangSanitizer.Solution(challenge, pairs + "a", limits), 64);
            Refused(ProofLangSanitizer.Solution(challenge, Encoding.UTF8.GetBytes(greek + "a"), limits), 64);
        });
    }

    [Test]
    public void TheSizeIsFoundBeforeAnythingElseTest()
    {
        var challenge = ProofLangRuns.Challenge().Value!;
        var limits = new ProofLangLimits { MaxSolutionBytes = 16 };

        Assert.Multiple(() =>
        {
            // Each of these breaks another rule on its first line, and is refused for its size.
            Refused(ProofLangSanitizer.Solution(challenge, "run_cmd x\t\"open and longer than sixteen bytes", limits), 16);
            Refused(ProofLangSanitizer.Solution(challenge, new byte[17], limits), 16);
            Assert.That(ProofLangSanitizer.Solution(challenge, "by simp", limits).IsAccepted, Is.True);
        });
    }

    [Test]
    public void ALimitsObjectCanOnlyLowerTheCeilingsTest()
    {
        var raised = new ProofLangLimits { MaxChallengeBytes = int.MaxValue, MaxSolutionBytes = int.MaxValue, MaxModuleBytes = int.MaxValue };
        var lowered = new ProofLangLimits { MaxChallengeBytes = 0, MaxSolutionBytes = -5, MaxModuleBytes = 100 };

        Assert.Multiple(() =>
        {
            Assert.That(raised.MaxChallengeBytes, Is.EqualTo(ProofLangLimits.CHALLENGE_BYTES));
            Assert.That(raised.MaxSolutionBytes, Is.EqualTo(ProofLangLimits.SOLUTION_BYTES));
            Assert.That(raised.MaxModuleBytes, Is.EqualTo(ProofLangLimits.MODULE_BYTES));
            Assert.That(lowered.MaxChallengeBytes, Is.EqualTo(1));
            Assert.That(lowered.MaxSolutionBytes, Is.EqualTo(1));
            Assert.That(lowered.MaxModuleBytes, Is.EqualTo(100));
            Assert.That(ProofLangLimits.Default.MaxSolutionBytes, Is.EqualTo(ProofLangLimits.SOLUTION_BYTES));
        });
    }

    #endregion

    #region Time Tests

    [Test]
    public void TheTimeIsLinearInTheTextWhateverItIsMadeOfTest()
    {
        // Texts of the largest size, each made to cost a reading that looks back or ahead as much as it can.
        var size = ProofLangLimits.SOLUTION_BYTES;
        var texts = new Dictionary<string, string>
        {
            ["openings of comments"] = Repeat("/- ", size),
            ["nested comments, closed"] = Repeat("/- ", size / 2) + Repeat("-/ ", size / 2),
            ["quotes"] = Repeat("\" ", size),
            ["opened namespaces without their in"] = Repeat("open a ", size),
            ["options without their in"] = "set_option " + Repeat("a ", size - 11),
            ["closing brackets"] = Repeat("] ", size - 9) + "theorem",
            ["attribute lists"] = Repeat("@[a] ", size - 9) + "theorem",
            ["braces of interpolated strings"] = Repeat("s!\"{ ", size),
            ["apostrophes behind symbols"] = Repeat("+'", size),
            ["dots and guillemets"] = Repeat("a.\u00abb\u00bb.", size / 2),
            ["commands"] = Repeat("end ", size),
            ["scopes closed by name on one line"] = Repeat("end a ", size),
            ["scopes closed by name on the next line"] = Repeat("end\n a ", size),
            ["raw strings that do not end"] = "r" + Repeat("#", size / 2 - 1) + "\"" + Repeat("\"#", size / 4),
            ["hash signs before names"] = Repeat("#a ", size),
            ["commands of a hash sign"] = Repeat("#eval ", size),
            ["hash signs before the start of the longest command"] = Repeat("#transitivelyRequiredModules_tes ", size),
            ["options without a name"] = Repeat("set_option ", size),
            ["signs and brackets of a statement"] = "theorem a : " + Repeat("( := ) := ", size - 12)
        };

        var challenge = ProofLangRuns.Challenge().Value!;
        var watch = Stopwatch.StartNew();
        foreach (var (name, text) in texts)
        {
            var one = Stopwatch.StartNew();
            ProofLangRuns.Hold(ProofLangSanitizer.Solution(challenge, text).Refusal, text);
            ProofLangRuns.Hold(ProofLangSanitizer.Module(text, []).Refusal, text);
            ProofLangRuns.Hold(ProofLangSanitizer.Challenge(text[..CHALLENGE_CHARACTERS]).Refusal, text[..CHALLENGE_CHARACTERS]);
            TestContext.Out.WriteLine($"{name}: {one.ElapsedMilliseconds} ms for {text.Length} characters, read as a solution and as a module, and its start as a challenge");
        }

        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)), "texts of 64 KiB, each read as a solution and as a module: a quadratic reading of one of them takes far longer");
    }

    #endregion

    #region Tools

    private static string Fill(string head, int bytes)
    {
        return head + new string('x', bytes - head.Length);
    }

    private static string Repeat(string piece, int characters)
    {
        return string.Concat(Enumerable.Repeat(piece, characters / piece.Length));
    }

    private static void Refused<T>(ProofLangResult<T> result, int limit) where T : class
    {
        Assert.That(result.IsAccepted, Is.False);
        ProofLangRuns.Refused(result.Refusal, ProofRefusalCodes.TEXT_TOO_LONG, 0, "");
        Assert.That(result.Refusal!.Reason, Does.Contain(limit.ToString()));
    }

    #endregion
}
