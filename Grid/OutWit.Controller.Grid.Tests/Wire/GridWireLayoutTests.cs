using OutWit.Controller.Grid.Activities;
using OutWit.Controller.Grid.Model;
using OutWit.Controller.Testing;

namespace OutWit.Controller.Grid.Tests.Wire;

/// <summary>
/// The names of Grid's activities, and that nothing of Grid travels: Grid is host-only, a node does
/// not have its assemblies, so a type of Grid's on the wire could not be read there. What a node is
/// sent is the transformer and its variables (<see cref="WitActivityGridForEachAsBeforeTests"/>).
/// </summary>
[TestFixture]
public sealed class GridWireLayoutTests
{
    #region Constants

    private static readonly string BASELINE = RepositoryFiles.PathOf("Grid", "OutWit.Controller.Grid.Tests", "Wire", "wire-layout.baseline.json");

    #endregion

    #region Fields

    private readonly WireLayout m_layout = new(
        [typeof(WitActivityGridForEach).Assembly, typeof(WitGridTask).Assembly],
        new Dictionary<Type, object>());

    #endregion

    #region Layout Tests

    [Test]
    public void TheNamesScriptsUseAreTheBaselinesTest()
    {
        WireLayoutChecks.NamesAreTheBaselines(m_layout, BASELINE);
    }

    [Test]
    public void NothingOfGridTravelsTest()
    {
        WireLayoutChecks.LayoutIsTheBaselines(m_layout, BASELINE);

        Assert.That(m_layout.Types(), Is.Empty);
    }

    #endregion
}
