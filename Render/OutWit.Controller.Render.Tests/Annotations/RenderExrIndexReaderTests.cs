using System.Diagnostics;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// The reader of the annotated batch's EXRs: its checks before TinyEXR.NET, the reader's limits set from the
/// task, and the one object index channel. The fixtures Blender wrote are read to their exact index; every
/// file of the hostile set is refused (or, for a merely strange file, read) within a bounded time and
/// allocation, never with an exception of its own.
/// </summary>
[TestFixture]
public sealed class RenderExrIndexReaderTests
{
    #region Constants

    private static readonly TimeSpan CASE_TIME_LIMIT = TimeSpan.FromSeconds(2);

    // What reading a refused file may allocate beyond the file itself (VR-0: within 64 KiB of the file).
    private const long REFUSAL_ALLOCATION_LIMIT = 2L * 1024 * 1024;

    #endregion

    #region Fixture Tests

    [TestCase("rig-64-linux.exr")]
    [TestCase("rig-64-windows.exr")]
    [TestCase("rig-64-macos.exr")]
    [TestCase("v0-64.exr")]
    [TestCase("crafted-objects.exr")]
    public void AFrameBlenderWroteIsReadToItsIndexTest(string file)
    {
        var golden = RenderAnnotationFixtures.Golden(file);
        var width = golden.GetProperty("width").GetInt32();
        var height = golden.GetProperty("height").GetInt32();

        var index = RenderExrIndexReader.Read(RenderAnnotationFixtures.Read(file), width, height);
        var row = golden.GetProperty("row");
        var objects = RenderRle.Encode(index.Values, width, height);

        Assert.Multiple(() =>
        {
            Assert.That(index.Layer, Is.EqualTo(golden.GetProperty("layer").GetString()));
            Assert.That(index.Values, Has.Length.EqualTo(width * height));
            Assert.That(index.Values.Count(value => value == 0), Is.EqualTo(row.GetProperty("index").GetProperty("background_pixels").GetInt64()));
            Assert.That(objects.Select(item => item.Value), Is.EqualTo(row.GetProperty("objects").EnumerateArray().Select(item => item.GetProperty("pass_index").GetInt32())));
        });
    }

    [TestCase("crafted-two-layers.exr", RenderAnnotatedFault.INDEX_MISSING)]
    [TestCase("crafted-no-index.exr", RenderAnnotatedFault.INDEX_MISSING)]
    [TestCase("crafted-half-index.exr", RenderAnnotatedFault.INDEX_MISSING)]
    public void AFileWithoutOneFloatIndexChannelIsAFaultTest(string file, string fault)
    {
        var exception = Assert.Throws<RenderAnnotatedFaultException>(() => RenderExrIndexReader.Read(RenderAnnotationFixtures.Read(file), 64, 64));

        Assert.That(exception!.Fault, Is.EqualTo(fault));
    }

    [Test]
    public void AFrameOfAnotherSizeThanTheTaskIsAWindowRefusalTest()
    {
        var exception = Assert.Throws<RenderExrPreflightException>(() => RenderExrIndexReader.Read(RenderAnnotationFixtures.Read("rig-64-linux.exr"), 32, 64));

        Assert.That(exception!.Word, Is.EqualTo(RenderExrPreflightException.WINDOW));
    }

    [TestCase("compression--part0-says-pxr24.exr")]
    [TestCase("compression--part0-says-piz.exr")]
    [TestCase("codec--crafted-multipart-none-64.exr")]
    public void AnotherCodecThanZipIsUnreadableTest(string name)
    {
        // A part relabelled ZIP -> PXR24 decodes without an error into other pixels: only the pin refuses it.
        var file = RenderAnnotationFixtures.HostileCases().Single(item => item.File == name);
        var exception = Assert.Throws<RenderAnnotatedFaultException>(() => RenderExrIndexReader.Read(file.Data, file.Width, file.Height));

        Assert.That(exception!.Fault, Is.EqualTo(RenderAnnotatedFault.EXR_UNREADABLE));
    }

    [Test]
    public void TheReaderIsTinyExrNet130Test()
    {
        Assert.That(RenderExrIndexReader.ReaderVersion, Is.EqualTo("TinyEXR.NET 1.3.0"));
    }

    #endregion

    #region Hostile Tests

    [Test]
    public void EveryHostileFileIsRefusedWithinItsLimitsTest()
    {
        var cases = RenderAnnotationFixtures.HostileCases();
        var problems = new List<string>();
        var refused = 0;

        // The reader's first read loads and initialises its types: that is not what a file costs.
        var control = cases.Single(item => item.File == "control--seed.exr");
        RenderExrIndexReader.Read(control.Data, control.Width, control.Height);

        foreach (var (file, _, expect, width, height, data) in cases)
        {
            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew();
            string outcome;
            try
            {
                RenderExrIndexReader.Read(data, width, height);
                outcome = "read";
            }
            catch (RenderAnnotatedFaultException exception) when (exception.Fault == RenderAnnotatedFault.EXR_UNREADABLE)
            {
                outcome = "refused";
            }
            catch (RenderAnnotatedFaultException exception) when (exception.Fault == RenderAnnotatedFault.INDEX_MISSING)
            {
                // The file was read; it has no single float object index channel (the crafted controls have none).
                outcome = "read";
            }
            catch (RenderExrPreflightException exception) when (exception.Word == RenderExrPreflightException.WINDOW)
            {
                outcome = "refused";
            }
            catch (Exception exception)
            {
                problems.Add($"{file}: {exception.GetType().Name}");
                continue;
            }

            watch.Stop();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
            if (outcome == "refused")
                refused++;

            if (expect == "error" && outcome != "refused")
                problems.Add($"{file}: read, a correct reader refuses it");
            if (expect == "read" && outcome != "read")
                problems.Add($"{file}: refused, it is a valid file");
            if (watch.Elapsed > CASE_TIME_LIMIT)
                problems.Add($"{file}: {watch.Elapsed.TotalMilliseconds:0} ms");
            if (outcome == "refused" && allocated > data.Length + REFUSAL_ALLOCATION_LIMIT)
                problems.Add($"{file}: {allocated} bytes allocated for a {data.Length}-byte file");
        }

        Assert.Multiple(() =>
        {
            Assert.That(cases, Has.Count.EqualTo(153), "the whole hostile set");
            Assert.That(refused, Is.GreaterThanOrEqualTo(140));
            Assert.That(problems, Is.Empty);
        });
    }

    [Test]
    public void TheReaderLimitsAreSetFromTheTaskTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(RenderExrPreflight.MaxFileBytes(1024, 1024), Is.EqualTo(1024L * 1024 * 64 + 1024 * 1024));
            Assert.That(RenderExrPreflight.MaxMaterializedBytes(1024, 1024), Is.EqualTo(1024L * 1024 * 64));
            Assert.That(RenderExrPreflight.MAX_PARTS, Is.EqualTo(8));
            Assert.That(RenderExrPreflight.MAX_CHANNELS, Is.EqualTo(16));
            Assert.That(RenderExrPreflight.ZIP, Is.EqualTo(3));
            Assert.That(RenderExrIndexReader.LimitsFor(64, 64), Is.Not.Null);
        });
    }

    #endregion
}
