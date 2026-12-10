using OutWit.Common.MemoryPack;
using OutWit.Common.NUnit;
using OutWit.Common.Utils;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Tests.Variables;

[TestFixture]
public sealed class RenderObjectPassIndexDataTests
{
    #region Is Tests

    [Test]
    public void IsEqualTest()
    {
        var data = Create();
        Assert.That(data, Was.EqualTo(data.Clone()));
    }

    [Test]
    public void IsNotEqualDifferentNameTest()
    {
        Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.Name, "Sphere")));
    }

    [Test]
    public void IsNotEqualDifferentTypeTest()
    {
        Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.Type, "CURVE")));
    }

    [Test]
    public void IsNotEqualDifferentPassIndexTest()
    {
        Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.PassIndex, 2)));
    }

    [Test]
    public void IsNotEqualDifferentHideRenderTest()
    {
        Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.HideRender, true)));
    }

    #endregion

    #region Clone Tests

    [Test]
    public void ClonePreservesAllFieldsTest()
    {
        var clone = Create().With(me => me.HideRender, true).Clone();

        Assert.That(clone.Name, Is.EqualTo("Cube"));
        Assert.That(clone.Type, Is.EqualTo("MESH"));
        Assert.That(clone.PassIndex, Is.EqualTo(1));
        Assert.That(clone.HideRender, Is.True);
    }

    #endregion

    #region MemoryPack Tests

    [Test]
    public void MemoryPackRoundtripTest()
    {
        var data = Create().With(me => me.HideRender, true);

        Assert.That(data.MemoryPackClone(), Was.EqualTo(data));
    }

    #endregion

    #region ToString Tests

    [Test]
    public void ToStringNamesTheObjectTest()
    {
        Assert.That(Create().ToString(), Does.Contain("Cube").And.Contain("MESH"));
    }

    #endregion

    #region Tools

    private static RenderObjectPassIndexData Create()
    {
        return new RenderObjectPassIndexData { Name = "Cube", Type = "MESH", PassIndex = 1, HideRender = false };
    }

    #endregion
}
