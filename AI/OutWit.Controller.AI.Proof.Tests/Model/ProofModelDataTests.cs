using System.Reflection;
using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Tests.Model;

/// <summary>
/// The wire types as values: every member travels, every member counts in a comparison, a copy
/// is equal and apart, and an object nothing has filled is no verdict.
/// </summary>
[TestFixture]
public sealed class ProofModelDataTests
{
    #region Constants

    private static readonly ProofExportCheckData CHECK = new()
    {
        Verdict = ProofExportCodes.ACCEPTED,
        Line = 3,
        Reason = "a reason",
        Sha256 = new string('a', 64),
        Bytes = 472_539_390,
        BlobSha256 = new string('b', 64),
        BlobBytes = 80_948_380,
        Lines = 8_787_577,
        Names = 5,
        Levels = 6,
        Expressions = 7,
        Constants = 62_656,
        Theorems = 8,
        LongestLine = 1_811,
        LargestLiteralDigits = 9,
        DeepestTerm = 354,
        DuplicatesChecked = true
    };

    private static readonly ProofExportMetaData META = new()
    {
        Verdict = ProofExportCodes.META_INVALID,
        Reason = "a reason",
        Exporter = "lean4export",
        ExporterVersion = "3.1.0",
        Format = "3.1.1",
        Lean = "4.36.0",
        LeanGithash = "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9"
    };

    #endregion

    #region Value Tests

    [Test]
    public void AVerdictRoundTripsThroughMemoryPackAndComparesByValueTest()
    {
        var check = MemoryPackSerializer.Deserialize<ProofExportCheckData>(MemoryPackSerializer.Serialize(CHECK))!;
        var meta = MemoryPackSerializer.Deserialize<ProofExportMetaData>(MemoryPackSerializer.Serialize(META))!;

        Assert.Multiple(() =>
        {
            Assert.That(check.Is(CHECK), Is.True);
            Assert.That(meta.Is(META), Is.True);
            Assert.That(check.Lines, Is.EqualTo(8_787_577));
            Assert.That(check.DuplicatesChecked, Is.True);
            Assert.That(meta.LeanGithash, Is.EqualTo(META.LeanGithash));
            Assert.That(MemoryPackSerializer.Serialize(CHECK), Is.EqualTo(MemoryPackSerializer.Serialize(CHECK.Clone())), "equal values are the same bytes");
        });
    }

    [Test]
    public void EveryMemberCountsInAComparisonAndIsCopiedTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var model in new ModelBase[] { CHECK, META })
            {
                var clone = model.Clone();
                Assert.That(clone, Is.Not.SameAs(model));
                Assert.That(clone.Is(model), Is.True, model.GetType().Name);
                Assert.That(model.Is(Activator.CreateInstance(model.GetType()) as ModelBase ?? model), Is.False);

                foreach (var property in model.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.CanWrite))
                {
                    var changed = model.Clone();
                    property.SetValue(changed, Other(property.GetValue(model)));
                    Assert.That(changed.Is(model), Is.False, $"{model.GetType().Name}.{property.Name}");
                    Assert.That(property.GetValue(clone), Is.EqualTo(property.GetValue(model)), $"{model.GetType().Name}.{property.Name}");
                }
            }

            Assert.That(CHECK.Is(META), Is.False);
            Assert.That(META.Is(CHECK), Is.False);
        });
    }

    [Test]
    public void AnObjectNothingHasFilledIsNoVerdictTest()
    {
        var check = new ProofExportCheckData();
        var meta = new ProofExportMetaData();

        Assert.Multiple(() =>
        {
            Assert.That(check.Verdict, Is.Empty);
            Assert.That(check.IsAccepted, Is.False);
            Assert.That(meta.IsAccepted, Is.False);
            Assert.That(new ProofExportCheckData { Verdict = ProofExportCodes.ACCEPTED }.IsAccepted, Is.True);
            Assert.That(new ProofExportCheckData { Verdict = ProofExportCodes.JSON_INVALID }.IsAccepted, Is.False);
            Assert.That(new ProofExportCheckData { Verdict = "Accepted" }.IsAccepted, Is.False, "the word, exactly");
        });
    }

    [Test]
    public void AVerdictSaysWhatItIsButNotItsReasonNorItsDigestsTest()
    {
        var text = CHECK.ToString();

        Assert.That(text, Does.Contain("accepted").And.Contain("8787577").And.Contain("62656").And.Contain("354"));
        Assert.That(text, Does.Not.Contain("a reason").And.Not.Contain("aaaa").And.Not.Contain("bbbb"));
    }

    [Test]
    public void TheCodesAreTheTenOfTheContractTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofExportCodes.All, Is.EquivalentTo(new[]
            {
                "meta_invalid", "index_invalid", "entry_duplicate", "line_too_long", "literal_too_long", "term_too_deep", "json_invalid", "theorem_missing", "too_large",
                "compression_invalid"
            }));
            Assert.That(ProofExportCodes.All, Has.None.EqualTo(ProofExportCodes.ACCEPTED));
            Assert.That(ProofExportCodes.ACCEPTED, Is.EqualTo("accepted"));
            Assert.That(() => ((ICollection<string>)ProofExportCodes.All).Add("another"), Throws.InstanceOf<NotSupportedException>(), "no caller can change the set");
        });
    }

    #endregion

    #region Tools

    private static object Other(object? value)
    {
        return value switch
        {
            string text => text + "x",
            long number => number + 1,
            int number => number + 1,
            bool flag => !flag,
            _ => throw new InvalidOperationException($"a member of a type the test does not know: {value?.GetType().Name}")
        };
    }

    #endregion
}
