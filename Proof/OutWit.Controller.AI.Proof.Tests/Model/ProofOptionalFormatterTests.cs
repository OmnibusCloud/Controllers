using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using MemoryPack;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Model;

/// <summary>
/// A row and a result with equal members are the same bytes, whatever lies in the unused bytes of a number that may
/// be missing: what the server keeps is ordered by those bytes, and nothing of a machine's memory may travel in them.
/// </summary>
[TestFixture]
public sealed class ProofOptionalFormatterTests
{
    #region Tests

    [Test]
    public void EqualRowsAreTheSameBytesTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Row(0xFF), Is.EqualTo(Row(0x00)));
            Assert.That(Result(0xFF), Is.EqualTo(Result(0x00)));
        });
    }

    [TestCase(null)]
    [TestCase(0L)]
    [TestCase(long.MaxValue)]
    public void ANumberComesBackAsItWasTest(long? number)
    {
        var row = MemoryPackSerializer.Deserialize<ProofResultData>(MemoryPackSerializer.Serialize(new ProofResultData { Heartbeats = number, ExportBytes = number, Seconds = number / 2.0 }))!;
        Assert.That((row.Heartbeats, row.ExportBytes, row.Seconds), Is.EqualTo((number, number, number / 2.0)));
    }

    [Test]
    public void AThirdWordForWhetherThereIsANumberIsRefusedTest()
    {
        // The last member of a result is a missing list, four bytes, and before it stands the one byte of a missing number.
        var image = MemoryPackSerializer.Serialize(new ProofResultBatchData());
        Assert.That(image[^5..], Is.EqualTo(new byte[] { 0, 0xFF, 0xFF, 0xFF, 0xFF }));

        image[^5] = 2;
        Assert.Throws<MemoryPackSerializationException>(() => MemoryPackSerializer.Deserialize<ProofResultBatchData>([.. image, .. new byte[8]]));
    }

    #endregion

    #region Tools

    private static byte[] Row(byte unused)
    {
        return MemoryPackSerializer.Serialize(new ProofResultData { Heartbeats = Optional(1000L, unused), ExportBytes = Optional(2000L, unused), Seconds = Optional(1.5, unused) });
    }

    private static byte[] Result(byte unused)
    {
        return MemoryPackSerializer.Serialize(new ProofResultBatchData { PeakBytes = Optional(1L << 30, unused) });
    }

    /// <summary>A number whose unused bytes, those between its flag and its value, hold something.</summary>
    private static T? Optional<T>(T value, byte unused) where T : unmanaged
    {
        T? number = value;
        MemoryMarshal.CreateSpan(ref Unsafe.As<T?, byte>(ref number), Unsafe.SizeOf<T?>())[1..^Unsafe.SizeOf<T>()].Fill(unused);
        return number;
    }

    #endregion
}
