using System.Collections.Immutable;
using System.Collections.ObjectModel;
using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Adapters;

/// <summary>
/// The one place an adapter sets a collection: whatever the values are, the variable gets a list of its own, in their
/// order, which a server keeps by its type. The values a test gives it are of the kinds code makes: the types the
/// compiler makes of a collection expression typed as an interface, an iterator and a query, which a server cannot keep
/// as they are, and a read-only wrapper, an immutable list, an array and a list.
/// </summary>
[TestFixture]
public sealed class ProofAdapterToolsTests
{
    #region Constants

    private const string RETURNED = "result";

    #endregion

    #region Tests

    [Test]
    public void WhatTheCompilerMakesOfACollectionExpressionAServerCannotKeepTest()
    {
        IReadOnlyList<string> spread = [.. Enumerable.Repeat("p", 3)];
        IReadOnlyList<string> written = ["p", "q"];
        IReadOnlyList<string> single = ["p"];

        Assert.Multiple(() =>
        {
            foreach (var source in new IEnumerable<string>[] { spread, written, single, Iterator(), Enumerable.Repeat("p", 2).Select(text => text + "!") })
                Assert.That(ProofJobSnapshot.Unkept(source), Is.Not.Null, $"a {source.GetType()}");
        });
    }

    [Test]
    public void ATextsVariableGetsAListAServerKeepsWhateverItIsGivenTest()
    {
        IReadOnlyList<string> spread = [.. Enumerable.Repeat("p", 3)];
        IReadOnlyList<string> written = ["p", "q"];
        IReadOnlyList<string> single = ["p"];

        AssertListed(spread, written, single, Iterator(), Enumerable.Repeat("p", 2).Select(text => text + "!"), new ReadOnlyCollection<string>(["p", "q"]),
            ImmutableList.Create("p", "q"), Array.Empty<string>(), new[] { "a", "b" }, new List<string> { "a", "b" });
    }

    [Test]
    public void APackagesVariableGetsAListAServerKeepsWhateverItIsGivenTest()
    {
        var package = new ProofBatchData { Ticket = "t" };
        IReadOnlyList<ProofBatchData?> spread = [.. Enumerable.Repeat(package, 2)];
        IReadOnlyList<ProofBatchData?> single = [package];

        AssertListed(spread, single, Enumerable.Repeat<ProofBatchData?>(package, 2).Where(_ => true), Array.Empty<ProofBatchData?>());
    }

    [Test]
    public void AVariableOfNoNameTakesNothingTest()
    {
        Assert.That(ProofAdapterTools.TrySetList(new ProofHostVariables(), null, new[] { "a" }), Is.False);
    }

    #endregion

    #region Tools

    /// <summary>Holds the list the one place makes of each source to being a list of its own, of the values in their order, that a server keeps.</summary>
    private static void AssertListed<T>(params IEnumerable<T>[] sources)
    {
        Assert.Multiple(() =>
        {
            foreach (var source in sources)
            {
                var variables = new ProofHostVariables();
                Assert.That(ProofAdapterTools.TrySetList(variables, RETURNED, source), Is.True);
                var set = variables.Of(RETURNED);
                Assert.That(set, Is.TypeOf<List<T>>().And.Not.SameAs(source), $"made of a {source.GetType()}");
                Assert.That(set, Is.EqualTo(source), $"the values of a {source.GetType()}, in their order");
                Assert.That(ProofJobSnapshot.Unkept(set), Is.Null, $"made of a {source.GetType()}");
            }
        });
    }

    private static IEnumerable<string> Iterator()
    {
        yield return "p";
        yield return "q";
    }

    #endregion
}
