using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// The environment of a Lean process: only the controller's variables, the same names on every
/// machine of a platform, the home inside the item's folder, nothing of the machine's own (no
/// <c>CI</c>, which a library reads to change what a proof does).
/// </summary>
[TestFixture]
public sealed class ProofLeanEnvironmentTests
{
    #region Constants

    private static readonly ProofLeanSetup SETUP = new() { Root = Path.Combine("toolchain", "lean"), SearchPath = ["mathlib", "prelude"] };

    #endregion

    #region Tests

    [Test]
    public void OnlyTheControllersVariablesArePassedTest()
    {
        var variables = ProofLeanEnvironment.For(SETUP, "item", "abc");
        var expected = OperatingSystem.IsWindows()
            ? new[] { "LEAN_PATH", "PATH", "HOME", "LEAN_ABORT_ON_PANIC", "USERPROFILE", "TEMP", "TMP", "SystemRoot", ProofLeanEnvironment.NONCE }
            : new[] { "LEAN_PATH", "PATH", "HOME", "LEAN_ABORT_ON_PANIC", "TMPDIR", ProofLeanEnvironment.NONCE };

        Assert.Multiple(() =>
        {
            Assert.That(variables.Keys, Is.EquivalentTo(expected));
            Assert.That(variables.Keys, Has.None.EqualTo("CI"));
            Assert.That(variables["HOME"], Is.EqualTo("item"));
            Assert.That(variables["PATH"], Is.EqualTo(SETUP.Bin));
            Assert.That(variables[ProofLeanEnvironment.NONCE], Is.EqualTo("abc"));
            Assert.That(variables[ProofLeanEnvironment.LEAN_PATH], Is.EqualTo("mathlib" + Path.PathSeparator + "prelude"));
        });
    }

    [Test]
    public void NoNonceMeansNoVariableTest()
    {
        Assert.That(ProofLeanEnvironment.For(SETUP, "item", "").Keys, Has.None.EqualTo(ProofLeanEnvironment.NONCE));
    }

    [Test]
    public void TheMachinesOwnVariablesAreNotPassedTest()
    {
        var before = Environment.GetEnvironmentVariable("CI");
        Environment.SetEnvironmentVariable("CI", "true");
        try
        {
            Assert.That(ProofLeanEnvironment.For(SETUP, "item", "abc").Keys, Has.None.EqualTo("CI"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("CI", before);
        }
    }

    [Test]
    public void APooledProcessGetsTheNonceFileAndTheRootTest()
    {
        var variables = ProofLeanEnvironment.ForPool(SETUP, "pooled", Path.Combine("pooled", "nonce"));
        var one = ProofLeanEnvironment.For(SETUP, "pooled", "");

        Assert.Multiple(() =>
        {
            Assert.That(variables.Keys, Is.EquivalentTo(one.Keys.Append(ProofLeanEnvironment.NONCE_FILE).Append(ProofLeanEnvironment.LEAN_SYSROOT)));
            Assert.That(variables.Keys, Has.None.EqualTo(ProofLeanEnvironment.NONCE), "a nonce fixed at the start would serve every item");
            Assert.That(variables[ProofLeanEnvironment.NONCE_FILE], Is.EqualTo(Path.Combine("pooled", "nonce")));
            Assert.That(variables[ProofLeanEnvironment.LEAN_SYSROOT], Is.EqualTo(SETUP.Root));
            Assert.That(variables["HOME"], Is.EqualTo("pooled"));
        });
    }

    #endregion
}
