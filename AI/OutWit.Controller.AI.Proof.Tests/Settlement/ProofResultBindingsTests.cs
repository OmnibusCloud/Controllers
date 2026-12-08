using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Variables;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>What the platform says a result came back for, remembered by the result object and by nothing it carries.</summary>
[TestFixture]
public sealed class ProofResultBindingsTests
{
    #region Binding Tests

    [Test]
    public void AResultIsBoundToThePackageItWasToldForTest()
    {
        var (package, result) = (new ProofBatchData { Ticket = "one" }, new ProofResultBatchData { Ticket = "another" });
        Assert.That(ProofResultBindings.TicketOf(result), Is.Null, "nothing was told yet");

        // Grid finds the method on the collection by its name.
        typeof(WitVariableProofResultBatchCollection).GetMethod("OnGridAnswer", [typeof(object), typeof(object)])!.Invoke(new WitVariableProofResultBatchCollection("returned"), [package, result]);

        Assert.That(ProofResultBindings.TicketOf(result), Is.EqualTo("one"), "the platform's word, whatever the result says");
        Assert.That(ProofResultBindings.TicketOf(result.Clone()), Is.Null, "a copy is another object");
    }

    [Test]
    public void AResultToldForTwoPackagesIsBoundToNeitherTest()
    {
        var result = new ProofResultBatchData();
        ProofResultBindings.Bind(new ProofBatchData { Ticket = "one" }, result);
        ProofResultBindings.Bind(new ProofBatchData { Ticket = "one" }, result);
        Assert.That(ProofResultBindings.TicketOf(result), Is.EqualTo("one"), "told twice for one package");

        ProofResultBindings.Bind(new ProofBatchData { Ticket = "two" }, result);
        ProofResultBindings.Bind(new ProofBatchData { Ticket = "one" }, result);
        Assert.That(ProofResultBindings.TicketOf(result), Is.Empty);
    }

    [Test]
    public void WhatIsNoPackageAndNoResultIsNotRememberedTest()
    {
        var result = new ProofResultBatchData();

        Assert.DoesNotThrow(() =>
        {
            ProofResultBindings.Bind(null, null);
            ProofResultBindings.Bind(null, result);
            ProofResultBindings.Bind("one", result);
            ProofResultBindings.Bind(new ProofBatchData(), null);
            ProofResultBindings.Bind(new ProofBatchData(), "one");
            ProofResultBindings.Bind(new ProofBatchData { Ticket = null! }, new ProofResultBatchData());
        });
        Assert.That(ProofResultBindings.TicketOf(result), Is.Null);
    }

    [Test]
    public void ItHoldsUnderManyThreadsTest()
    {
        var results = Enumerable.Range(0, 2_000).Select(_ => new ProofResultBatchData()).ToList();
        Parallel.For(0, results.Count, at => ProofResultBindings.Bind(new ProofBatchData { Ticket = $"{at}" }, results[at]));

        Assert.That(results.Select(ProofResultBindings.TicketOf), Is.EqualTo(Enumerable.Range(0, results.Count).Select(at => $"{at}")));
    }

    #endregion
}
