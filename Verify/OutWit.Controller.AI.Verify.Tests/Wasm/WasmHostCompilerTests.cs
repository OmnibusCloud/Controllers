using OutWit.Controller.AI.Wasm;
using Wasmtime;
using WasmModule = Wasmtime.Module;

namespace OutWit.Controller.AI.Verify.Tests.Wasm;

/// <summary>
/// A host compiles a module on an engine that goes afterwards. Nothing else may differ: the code is the
/// code its own engine would have made, whatever the host's settings, and a run ends the same way at the
/// same cost.
/// </summary>
[TestFixture]
public sealed class WasmHostCompilerTests
{
    #region Constants

    private const long FUEL = 2_000_000_000;
    private const long MEMORY_BYTES = 16 << 20;
    private const int WALL_MS = 60_000;

    #endregion

    #region Fields

    private string m_root = null!;

    #endregion

    #region Setup

    [OneTimeSetUp]
    public void Setup()
    {
        m_root = Path.Combine(Path.GetTempPath(), $"witai_wasmcompiler_{Guid.NewGuid():N}");
        Directory.CreateDirectory(m_root);
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        if (m_root != null && Directory.Exists(m_root))
            Directory.Delete(m_root, recursive: true);
    }

    #endregion

    #region Tests

    [Test]
    public void TheCodeIsTheCodeOfTheHostsOwnEngineTest([Values] bool parallel, [Values] bool explicitTraps, [Values] bool exceptions)
    {
        using var host = new WasmHost(parallel, explicitTraps, exceptions);
        foreach (var (what, bytes) in Programs())
        {
            using var own = WasmModule.FromBytes(host.Engine, "main.wasm", bytes);
            using var handedOver = host.Compile("main.wasm", bytes);

            Assert.That(handedOver.Serialize(), Is.EqualTo(own.Serialize()), what);
            Assert.That(handedOver.Name, Is.EqualTo(own.Name), what);
        }
    }

    [Test]
    public void ARunEndsTheSameWayAtTheSameCostTest([Values] bool explicitTraps)
    {
        using var host = new WasmHost(parallelCompilation: true, explicitTraps);
        foreach (var (what, bytes) in Programs())
        {
            using var own = WasmModule.FromBytes(host.Engine, "main.wasm", bytes);
            using var handedOver = host.Compile("main.wasm", bytes);

            var expected = Run(host, own);
            var actual = Run(host, handedOver);

            Assert.Multiple(() =>
            {
                Assert.That(actual.Verdict, Is.EqualTo(expected.Verdict), what);
                Assert.That(actual.ExitCode, Is.EqualTo(expected.ExitCode), what);
                Assert.That(actual.Trap, Is.EqualTo(expected.Trap), what);
                Assert.That(actual.Fault, Is.EqualTo(expected.Fault), what);
                Assert.That(actual.FuelConsumed, Is.EqualTo(expected.FuelConsumed), what);
                Assert.That(actual.PeakMemoryBytes, Is.EqualTo(expected.PeakMemoryBytes), what);
            });
        }
    }

    [Test]
    public void TheCompilingEngineGoesWithTheLastLotTest()
    {
        using var host = new WasmHost();
        using var alone = host.Compile("alone", WasmHostModules.Copy());
        Assert.That(host.HasCompilingEngine, Is.False, "a module outside a lot is a lot of its own");

        var first = host.EnterCompileLot();
        Assert.That(host.HasCompilingEngine, Is.False, "nothing is compiled yet");
        using var one = host.Compile("one", WasmHostModules.Copy());
        Assert.That(host.HasCompilingEngine, Is.True, "the next module of the lot uses it again");

        var second = host.EnterCompileLot();
        first.Dispose();
        first.Dispose();
        Assert.That(host.HasCompilingEngine, Is.True, "another lot is under way, and a lot ends once");

        second.Dispose();
        Assert.That(host.HasCompilingEngine, Is.False);
        Assert.That(Run(host, one).Verdict, Is.EqualTo(Run(host, alone).Verdict), "the modules live on without it");
    }

    [Test]
    public void AModuleThatDoesNotCompileIsRefusedInTheSameWordsTest()
    {
        using var host = new WasmHost();
        var bytes = WasmHostExceptionModules.ThrowAndCatch();

        var expected = Assert.Throws<WasmtimeException>(() => WasmModule.FromBytes(host.Engine, "main.wasm", bytes));
        var actual = Assert.Throws<WasmtimeException>(() => host.Compile("main.wasm", bytes));

        Assert.That(actual!.Message, Is.EqualTo(expected!.Message));
        Assert.That(host.HasCompilingEngine, Is.False);
    }

    #endregion

    #region Tools

    /// <summary>Programs of the kinds the sandboxes meet: one that ends well or not by its files, and one with many functions.</summary>
    private static IEnumerable<(string What, byte[] Bytes)> Programs()
    {
        yield return ("a copy of a file that is not there", WasmHostModules.Copy());
        yield return ("a loop with a result", WasmHostExceptionModules.Sum(1000, throws: false));
    }

    private WasmHostRunOutcome Run(WasmHost host, WasmModule module)
    {
        return host.Run(module, new WasmHostRunRequest
        {
            Argv = ["main.wasm"],
            CaptureDirectory = Path.Combine(m_root, "capture"),
            Fuel = FUEL,
            MemoryBytes = MEMORY_BYTES,
            WallMs = WALL_MS
        });
    }

    #endregion
}
