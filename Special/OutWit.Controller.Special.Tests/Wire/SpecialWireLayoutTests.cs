using OutWit.Controller.Special.Activities;
using OutWit.Controller.Testing;

namespace OutWit.Controller.Special.Tests.Wire;

/// <summary>
/// The names and the wire layout of the control-flow activities: stored scripts use the names, and a
/// node may be given any of these activities.
/// </summary>
[TestFixture]
public sealed class SpecialWireLayoutTests
{
    #region Constants

    private static readonly string BASELINE = RepositoryFiles.PathOf("Special", "OutWit.Controller.Special.Tests", "Wire", "wire-layout.baseline.json");

    #endregion

    #region Fields

    private readonly WireLayout m_layout = new(
        [typeof(WitActivitySpecialIf).Assembly],
        new Dictionary<Type, object>());

    #endregion

    #region Layout Tests

    [Test]
    public void TheNamesScriptsUseAreTheBaselinesTest()
    {
        WireLayoutChecks.NamesAreTheBaselines(m_layout, BASELINE);
    }

    [Test]
    public void EveryTypeThatTravelsHasTheBaselinesLayoutTest()
    {
        WireLayoutChecks.LayoutIsTheBaselines(m_layout, BASELINE);
    }

    [Test]
    public void TheBytesOfTheBaselineAreReadTest()
    {
        WireLayoutChecks.TheBaselinesBytesAreRead(m_layout, BASELINE);
    }

    #endregion
}
