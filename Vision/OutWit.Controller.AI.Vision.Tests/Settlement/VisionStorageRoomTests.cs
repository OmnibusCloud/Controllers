using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Settlement;

/// <summary>The room a job has on the server, as its blob service says it: a number when there is one, 0 when nothing is said.</summary>
[TestFixture]
public sealed class VisionStorageRoomTests
{
    #region Fields

    private string m_folder = null!;

    #endregion

    #region Setup

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), $"witai_vision_room_{Guid.NewGuid():N}");
    }

    [TearDown]
    public void TearDown()
    {
        VisionRigModules.TryDelete(m_folder);
    }

    #endregion

    #region Tests

    [TestCase(0L, 0L)]
    [TestCase(-1L, 0L)]
    [TestCase(5_368_709_120L, 5_368_709_120L)]
    public async Task TheRoomIsWhatTheServerSaysTest(long said, long room)
    {
        Assert.That(await VisionStorageRoom.OfAsync(new VisionTestBlobService(m_folder) { StorageRoom = said }), Is.EqualTo(room));
    }

    [Test]
    public async Task AServerThatSaysNothingRefusesNothingTest()
    {
        Assert.That(await VisionStorageRoom.OfAsync(new VisionTestBlobServiceSilent()), Is.Zero, "a server without the question");
        Assert.That(await VisionStorageRoom.OfAsync(new VisionTestBlobServiceFailing()), Is.Zero, "a server that cannot answer it");
    }

    #endregion
}
