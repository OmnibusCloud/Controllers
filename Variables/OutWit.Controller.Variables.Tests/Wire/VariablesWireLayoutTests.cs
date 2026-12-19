using OutWit.Controller.Variables.Activities;
using OutWit.Controller.Variables.Model;
using OutWit.Engine.Data.Arrays;
using OutWit.Engine.Data.Processing;
using OutWit.Engine.Data.References;
using OutWit.Engine.Interfaces;
using OutWit.Controller.Testing;

namespace OutWit.Controller.Variables.Tests.Wire;

/// <summary>
/// The names and the wire layout of the variables, their activities and <see cref="WitColor"/>: every
/// controller, every stored script and every deployed node is built against them.
/// </summary>
[TestFixture]
public sealed class VariablesWireLayoutTests
{
    #region Constants

    private static readonly string BASELINE = RepositoryFiles.PathOf("Variables", "OutWit.Controller.Variables.Tests", "Wire", "wire-layout.baseline.json");

    #endregion

    #region Fields

    private readonly WireLayout m_layout = new(
        [typeof(WitActivityInteger).Assembly, typeof(WitColor).Assembly],
        new Dictionary<Type, object>
        {
            [typeof(bool)] = true,
            [typeof(byte)] = (byte)200,
            [typeof(sbyte)] = (sbyte)-100,
            [typeof(short)] = (short)-30000,
            [typeof(ushort)] = (ushort)60000,
            [typeof(int)] = -2000000000,
            [typeof(uint)] = 4000000000u,
            [typeof(long)] = -9000000000000000000L,
            [typeof(ulong)] = 18000000000000000000UL,
            [typeof(float)] = 1.5f,
            [typeof(double)] = 2.25,
            [typeof(decimal)] = 3.125m,
            [typeof(string)] = "Value",
            [typeof(Guid)] = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff"),
            [typeof(DateTime)] = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            [typeof(DateTimeOffset)] = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(2)),
            [typeof(TimeSpan)] = new TimeSpan(1, 2, 3, 4, 5),
            [typeof(WitColor)] = new WitColor(1, 2, 3, 4),
            [typeof(WitArray)] = (WitArray)new IWitParameter[] { (WitReference)"Item" },
            [typeof(WitProcessingOptions)] = new WitProcessingOptions { Strategy = ProcessingStrategy.Queued, MaxClients = 3, CanRunInParallelOnClient = true }
        });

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
