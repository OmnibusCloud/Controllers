using System.Reflection;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The check of a plain export needs nothing of the zstd library: only the entries of
/// <c>ProofExportZstd</c> touch it. The model assembly is loaded a second time, into a context
/// of its own whose zstd library holds no type, and its entries are called there, whatever the
/// tests before it loaded into the tests' own context.
/// </summary>
[TestFixture]
public sealed class ProofExportPlainLoadTests
{
    #region Load Tests

    [Test]
    public void ThePlainEntriesRunWhereThereIsNoZstdLibraryTest()
    {
        var context = new ProofLoadContextWithoutZstd();
        var model = context.LoadFromAssemblyPath(typeof(ProofExportPrecheck).Assembly.Location);
        var bytes = ProofExportSample.Base().Export.ToBytes();

        var verdict = Invoke(model, nameof(ProofExportPrecheck), nameof(ProofExportPrecheck.Check), bytes, 5);
        var meta = Invoke(model, nameof(ProofExportPrecheck), nameof(ProofExportPrecheck.ReadMeta), bytes, 4);
        var asked = context.Asked.ToList();
        var compressed = Assert.Throws<TargetInvocationException>(() => Invoke(model, nameof(ProofExportZstd), nameof(ProofExportZstd.Check), bytes, 5));

        Assert.Multiple(() =>
        {
            Assert.That(model, Is.Not.SameAs(typeof(ProofExportPrecheck).Assembly), "a second copy of the model, in a context of its own");
            Assert.That(verdict.GetType().GetProperty("Verdict")!.GetValue(verdict), Is.EqualTo(ProofExportCodes.ACCEPTED));
            Assert.That(meta.GetType().GetProperty("Verdict")!.GetValue(meta), Is.EqualTo(ProofExportCodes.ACCEPTED));
            Assert.That(asked, Has.None.EqualTo(ProofLoadContextWithoutZstd.ZSTD), "the plain entries did not ask for the library");
            Assert.That(context.Asked, Does.Contain(ProofLoadContextWithoutZstd.ZSTD), "the entry for a compressed export did");
            Assert.That(compressed!.InnerException, Is.InstanceOf<TypeLoadException>(), "and got none of its types");
        });
    }

    #endregion

    #region Tools

    /// <summary>Calls a public entry of the copy of the model with an export, expectations of the copy's own type, and the defaults for the rest.</summary>
    private static object Invoke(Assembly model, string type, string method, byte[] export, int parameters)
    {
        var expectations = Activator.CreateInstance(model.GetType(typeof(ProofExportExpectations).FullName!)!)!;
        var entry = model.GetType(typeof(ProofExportPrecheck).Namespace + "." + type)!.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(candidate => candidate.Name == method && candidate.GetParameters().Length == parameters);
        var arguments = new object?[parameters];
        arguments[0] = new MemoryStream(export);
        arguments[1] = expectations;
        return entry.Invoke(null, arguments)!;
    }

    #endregion
}
