using System.Reflection;
using OutWit.Common.MemoryPack;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Variables;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// Which chunk each result was returned for: what Grid tells the return collection
/// (<see cref="WitVariableRenderAnnotatedBatchCollection.OnGridAnswer"/>) is remembered for the result object,
/// a result told for two chunks is bound to neither, anything else is not remembered, a copy is not bound,
/// and the collection's method has the exact signature Grid looks for.
/// </summary>
[TestFixture]
public sealed class RenderAnnotatedBatchBindingsTests
{
    #region Binding Tests

    [Test]
    public void AResultIsBoundToTheChunkItWasToldForTest()
    {
        var chunk = Chunk(1);
        var result = Result(1);

        new WitVariableRenderAnnotatedBatchCollection("rendered").OnGridAnswer(chunk, result);

        Assert.Multiple(() =>
        {
            Assert.That(RenderAnnotatedBatchBindings.ChunkOf(result), Is.SameAs(chunk));
            Assert.That(RenderAnnotatedBatchBindings.IsTold(result), Is.True);
        });
    }

    [Test]
    public void TheSameChunkToldTwiceChangesNothingTest()
    {
        var chunk = Chunk(1);
        var result = Result(1);

        RenderAnnotatedBatchBindings.Bind(chunk, result);
        RenderAnnotatedBatchBindings.Bind(chunk, result);

        Assert.That(RenderAnnotatedBatchBindings.ChunkOf(result), Is.SameAs(chunk));
    }

    [Test]
    public void AResultToldForTwoChunksIsBoundToNeitherTest()
    {
        var result = Result(1);

        RenderAnnotatedBatchBindings.Bind(Chunk(1), result);
        RenderAnnotatedBatchBindings.Bind(Chunk(33), result);

        Assert.Multiple(() =>
        {
            Assert.That(RenderAnnotatedBatchBindings.ChunkOf(result), Is.Null);
            Assert.That(RenderAnnotatedBatchBindings.IsTold(result), Is.True);
        });
    }

    [Test]
    public void AnythingElseIsNotRememberedAndNothingThrowsTest()
    {
        var result = Result(1);

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => RenderAnnotatedBatchBindings.Bind(null, result));
            Assert.DoesNotThrow(() => RenderAnnotatedBatchBindings.Bind(Chunk(1), null));
            Assert.DoesNotThrow(() => RenderAnnotatedBatchBindings.Bind("a chunk", result));
            Assert.DoesNotThrow(() => RenderAnnotatedBatchBindings.Bind(Chunk(1), new RenderResultBatchData()));
            Assert.That(RenderAnnotatedBatchBindings.IsTold(result), Is.False);
        });
    }

    [Test]
    public void ACopyOfAResultIsNotBoundTest()
    {
        var result = Result(1);
        RenderAnnotatedBatchBindings.Bind(Chunk(1), result);

        Assert.Multiple(() =>
        {
            Assert.That(RenderAnnotatedBatchBindings.ChunkOf(result.Clone()), Is.Null, "a clone");
            Assert.That(RenderAnnotatedBatchBindings.ChunkOf(result.MemoryPackClone()), Is.Null, "a result read back from bytes");
        });
    }

    [Test]
    public void TheCollectionAnswersGridByTheExactSignatureAndKeepsNoGridTypeTest()
    {
        var type = typeof(WitVariableRenderAnnotatedBatchCollection);
        var method = type.GetMethod("OnGridAnswer", BindingFlags.Public | BindingFlags.Instance);

        Assert.Multiple(() =>
        {
            Assert.That(method, Is.Not.Null);
            Assert.That(method!.ReturnType, Is.EqualTo(typeof(void)));
            Assert.That(method.GetParameters().Select(parameter => parameter.ParameterType), Is.EqualTo(new[] { typeof(object), typeof(object) }));
            Assert.That(type.Assembly.GetReferencedAssemblies().Select(name => name.Name), Has.None.StartsWith("OutWit.Controller.Grid"),
                "Grid is a host module: the Render assembly references nothing of it");
        });
    }

    #endregion

    #region Tools

    private static RenderTaskBatchData Chunk(int first)
    {
        return new RenderTaskBatchData
        {
            SceneBlobId = Guid.NewGuid(),
            Tasks = Enumerable.Range(first, 4).Select(frame => new RenderTaskData { Frame = frame, TaskIndex = frame - 1 }).ToList()
        };
    }

    private static RenderAnnotatedBatchData Result(int first)
    {
        return new RenderAnnotatedBatchData { SceneBlobId = Guid.NewGuid(), FirstFrame = first, LastFrame = first + 3, Frames = 4, LabelDigest = new string('c', 64) };
    }

    #endregion
}
