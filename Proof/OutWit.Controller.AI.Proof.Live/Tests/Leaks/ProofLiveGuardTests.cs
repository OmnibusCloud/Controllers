using OutWit.Controller.AI.Proof.Live.Leaks;

namespace OutWit.Controller.AI.Proof.Live.Tests.Leaks;

[TestFixture]
public sealed class ProofLiveGuardTests
{
    #region Guard Tests

    [Test]
    public void AnHonestLineIsPrintedAsItIsTest()
    {
        var (guard, inner) = Guard();

        guard.WriteLine("  verdicts  : accepted 3, rejected 1");
        guard.Write("rows: ");
        guard.Write(9);
        guard.WriteLine();
        guard.Flush();

        Assert.That(Lines(inner), Is.EqualTo(new[] { "  verdicts  : accepted 3, rejected 1", "rows: 9" }));
        Assert.That(guard.Withheld, Is.Zero);
    }

    [Test]
    public void ALineThatNamesAMachineIsNotPrintedAndIsCountedLoudlyTest()
    {
        var (guard, inner) = Guard();

        guard.WriteLine("answer 1 of 3: profile, from LAB-BOX-07");
        guard.WriteLine($"the job {Guid.NewGuid()} goes on");
        guard.WriteLine("message: cannot open /home/someone/item.lean");
        guard.Flush();

        var lines = Lines(inner);
        Assert.That(guard.Withheld, Is.EqualTo(3));
        Assert.That(lines, Has.All.StartWith(ProofLiveGuard.LOUD + "LEAK"));
        Assert.That(string.Join("\n", lines), Does.Not.Contain("LAB-BOX").And.Not.Contain("/home/"));
    }

    [Test]
    public void ALineIsHeldWholeWhateverPiecesItIsWrittenInTest()
    {
        var (guard, inner) = Guard();

        guard.Write("answered by LAB-");
        guard.Write("BOX-07\r\nnext line\r\n");
        guard.Flush();

        Assert.That(Lines(inner), Has.Count.EqualTo(2));
        Assert.That(Lines(inner)[0], Does.StartWith(ProofLiveGuard.LOUD));
        Assert.That(Lines(inner)[1], Is.EqualTo("next line"));
    }

    [Test]
    public void AnUnfinishedLineIsHeldWhenTheOutputIsFlushedTest()
    {
        var (guard, inner) = Guard();

        guard.Write("C:\\Users\\someone");
        Assert.That(inner.ToString(), Is.Empty);

        guard.Flush();
        Assert.That(guard.Withheld, Is.EqualTo(1));
    }

    #endregion

    #region Tools

    private static (ProofLiveGuard Guard, StringWriter Inner) Guard()
    {
        var inner = new StringWriter();
        return (new ProofLiveGuard(inner, new ProofLiveLeaks(["LAB-BOX-07"])), inner);
    }

    private static List<string> Lines(StringWriter inner)
    {
        return [.. inner.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r'))];
    }

    #endregion
}
