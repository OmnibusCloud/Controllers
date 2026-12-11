using System.Runtime.InteropServices;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Tests.Mock;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// The RLE encoder held to pycocotools 2.0.11, byte for byte: every mask and index image of the fixture
/// (empty, full, single pixels at the corners, borders, holes, checkerboards, odd and degenerate sizes,
/// random shapes, many objects with values up to 32,767, the object index of real frames), its compressed
/// RLE string, pixel count and box as pycocotools gives them; and the one-pass encoder of an index image
/// against the one-mask encoder on every object.
/// </summary>
[TestFixture]
public sealed class RenderRleTests
{
    #region Fixture Tests

    [Test]
    public void EveryFixtureMaskIsWhatPycocotoolsWritesTest()
    {
        var cases = RenderAnnotationFixtures.RleCases();
        var differences = new List<string>();
        var masks = 0;

        foreach (var (source, kind, width, height, data, expected) in cases)
        {
            IReadOnlyList<RenderRleObject> objects = kind == "mask"
                ? [RenderRle.EncodeMask(data, width, height)]
                : RenderRle.Encode(MemoryMarshal.Cast<byte, float>(data.AsSpan()), width, height);

            var wanted = expected.EnumerateArray().ToList();
            if (objects.Count != wanted.Count)
            {
                differences.Add($"{source}: {objects.Count} objects, pycocotools {wanted.Count}");
                continue;
            }

            for (var i = 0; i < wanted.Count; i++)
            {
                masks++;
                var item = objects[i];
                var want = wanted[i];
                var box = want.GetProperty("box").EnumerateArray().Select(value => value.GetInt32()).ToArray();
                if (item.Value != (int)want.GetProperty("value").GetDouble()
                    || item.Counts != want.GetProperty("counts").GetString()
                    || item.Pixels != want.GetProperty("pixels").GetInt64()
                    || !item.Box.AsSpan().SequenceEqual(box))
                    differences.Add($"{source} value {item.Value}");
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(cases, Has.Count.GreaterThanOrEqualTo(250), "the whole fixture is read");
            Assert.That(masks, Is.GreaterThanOrEqualTo(900));
            Assert.That(differences, Is.Empty, "every mask's RLE, pixel count and box are pycocotools'");
        });
    }

    [Test]
    public void TheOnePassEncoderGivesEachObjectItsOwnMaskTest()
    {
        var mismatches = new List<string>();
        foreach (var (source, kind, width, height, data, _) in RenderAnnotationFixtures.RleCases())
        {
            if (kind != "index")
                continue;

            var index = MemoryMarshal.Cast<byte, float>(data.AsSpan()).ToArray();
            var mask = new byte[index.Length];
            foreach (var item in RenderRle.Encode(index, width, height))
            {
                for (var i = 0; i < index.Length; i++)
                    mask[i] = index[i] == item.Value ? (byte)1 : (byte)0;

                var single = RenderRle.EncodeMask(mask, width, height);
                if (single.Counts != item.Counts || single.Pixels != item.Pixels || !single.Box.AsSpan().SequenceEqual(item.Box))
                    mismatches.Add($"{source} value {item.Value}");
            }
        }

        Assert.That(mismatches, Is.Empty);
    }

    #endregion

    #region Encoding Tests

    [Test]
    public void AnEmptyMaskIsOneRunOfTheWholeFrameTest()
    {
        var item = RenderRle.EncodeMask(new byte[6], 3, 2);

        Assert.Multiple(() =>
        {
            Assert.That(item.Runs, Is.EqualTo(new uint[] { 6 }));
            Assert.That(item.Pixels, Is.Zero);
            Assert.That(item.Box, Is.EqualTo(new[] { 0, 0, 0, 0 }));
        });
    }

    [Test]
    public void TheMaskIsReadColumnByColumnTest()
    {
        // 3 wide, 2 high, row-major: the object is the top-right pixel and the whole bottom row.
        byte[] mask = [0, 0, 1, 1, 1, 1];
        var item = RenderRle.EncodeMask(mask, 3, 2);

        // Column-major: (0,0)=0 (0,1)=1 (1,0)=0 (1,1)=1 (2,0)=1 (2,1)=1.
        Assert.Multiple(() =>
        {
            Assert.That(item.Runs, Is.EqualTo(new uint[] { 1, 1, 1, 3 }));
            Assert.That(item.Counts, Is.EqualTo("1112"), "pycocotools' string for this mask");
            Assert.That(item.Pixels, Is.EqualTo(4));
            Assert.That(item.Box, Is.EqualTo(new[] { 0, 0, 3, 2 }));
        });
    }

    [Test]
    public void AFrameStartingWithTheObjectHasAnEmptyFirstRunTest()
    {
        var item = RenderRle.EncodeMask([1, 0, 0, 0], 2, 2);

        Assert.Multiple(() =>
        {
            Assert.That(item.Runs, Is.EqualTo(new uint[] { 0, 1, 3 }));
            Assert.That(item.Counts, Is.EqualTo("013"), "pycocotools' string for this mask");
        });
    }

    [Test]
    public void TheCompressedStringIsPycocotoolsAlphabetTest()
    {
        // pycocotools: rleToString([0, 1, 3]) and a full 1024x1024 frame.
        Assert.Multiple(() =>
        {
            Assert.That(RenderRle.ToCompressedString([0, 1, 3]), Is.EqualTo("013"));
            Assert.That(RenderRle.ToCompressedString([0, 1024 * 1024]), Is.EqualTo("0PPPP1"));
        });
    }

    [Test]
    public void AValueThatIsNoLabelIsRefusedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.Throws<InvalidDataException>(() => RenderRle.Encode(new[] { 0f, 0.5f }, 2, 1));
            Assert.Throws<InvalidDataException>(() => RenderRle.Encode(new[] { 0f, float.NaN }, 2, 1));
            Assert.Throws<InvalidDataException>(() => RenderRle.Encode(new[] { 0f, 32768f }, 2, 1));
            Assert.Throws<InvalidDataException>(() => RenderRle.Encode(new[] { 0f, -1f }, 2, 1));
            Assert.Throws<ArgumentException>(() => RenderRle.Encode(new[] { 0f, 1f, 2f }, 2, 1));
        });
    }

    #endregion
}
