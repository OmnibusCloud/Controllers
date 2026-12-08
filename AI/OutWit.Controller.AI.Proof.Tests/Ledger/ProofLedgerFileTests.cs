using System.Security.Cryptography;
using MemoryPack;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Ledger;

/// <summary>
/// The run's ledger as a file: what is written is read back; one that was cut, changed, written by another
/// version, or says what no activity writes, ends in words and is never used.
/// </summary>
[TestFixture]
public sealed class ProofLedgerFileTests
{
    #region Fields

    private string m_path = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_path = Path.Combine(Path.GetTempPath(), $"proof-ledger-{Guid.NewGuid():N}");
    }

    [TearDown]
    public void TearDown()
    {
        File.Delete(m_path);
    }

    #endregion

    #region File Tests

    [Test]
    public void ALedgerIsReadBackAsItWasWrittenTest([Range(0, 7)] int sections)
    {
        var ledger = Ledger(sections);
        ProofLedgerFile.Write(m_path, ledger);

        Assert.That(ProofLedgerFile.Read(m_path).Is(ledger), Is.True);
    }

    [Test]
    public void ASettledLedgerNamesItsDocumentsAndNothingElseTest()
    {
        var ledger = Ledger(0);
        ledger.Documents = [.. ProofRunDocuments.ALL.Select(word => new ProofLedgerDocumentData { Word = word, BlobId = Guid.NewGuid(), Sha256 = ProofRunRows.Digest(word), Bytes = 1 })];
        ProofLedgerFile.Write(m_path, ledger);

        Assert.That(ProofLedgerFile.Read(m_path).Is(ledger), Is.True);

        Refused("documents", changed => changed.Documents = [.. ledger.Documents.Skip(1)]);
        Refused("documents", changed => (changed.Documents, changed.Sections) = (ledger.Documents, Ledger(1).Sections));
        Refused("documents", changed => changed.Documents = [.. ledger.Documents.AsEnumerable().Reverse()]);
    }

    [Test]
    public void ADamagedFileIsRefusedWhateverWasDoneToItTest()
    {
        ProofLedgerFile.Write(m_path, Ledger(3));
        var bytes = File.ReadAllBytes(m_path);

        for (var at = 0; at < bytes.Length; at += 7)
        {
            var changed = bytes.ToArray();
            changed[at] ^= 1;
            File.WriteAllBytes(m_path, changed);
            Assert.That(() => ProofLedgerFile.Read(m_path), Throws.InvalidOperationException.With.Message.StartsWith("The run's ledger cannot be used"), $"byte {at}");
        }

        foreach (var length in new[] { 0, 7, 39, 40, bytes.Length - 1 })
        {
            File.WriteAllBytes(m_path, bytes[..length]);
            Assert.That(() => ProofLedgerFile.Read(m_path), Throws.InvalidOperationException, $"{length} bytes");
        }
    }

    [Test]
    public void AnotherVersionOfTheFormatIsRefusedInWordsTest()
    {
        ProofLedgerFile.Write(m_path, Ledger(1));
        var bytes = File.ReadAllBytes(m_path);
        bytes[4]++;
        File.WriteAllBytes(m_path, bytes);

        Assert.That(() => ProofLedgerFile.Read(m_path), Throws.InvalidOperationException.With.Message.Contains("another version of the format"));
    }

    [Test]
    public void AFileLongerThanALedgerIsNotReadTest()
    {
        File.WriteAllBytes(m_path, new byte[ProofLedgerFile.MAX_BYTES + 1]);

        Assert.That(() => ProofLedgerFile.Read(m_path), Throws.InvalidOperationException.With.Message.Contains("no ledger"));
    }

    #endregion

    #region Content Tests

    [Test]
    public void WhatNoActivityWritesIsRefusedTest()
    {
        Refused("another version of the controller", ledger => ledger.Version = "0.1.0");
        Refused("no set", ledger => ledger.ItemsBlobId = Guid.Empty);
        Refused("options", ledger => ledger.Options = null!);
        Refused("options", ledger => ledger.Options.RecheckRate = 7);
        Refused("options", ledger => ledger.Options.MaxHeartbeats = 0);
        Refused("no set", ledger => ledger.Sections = null!);
        Refused("fan-outs", ledger => ledger.Sections.Reverse());
        Refused("fan-outs", ledger => ledger.Sections.RemoveAt(0));
        Refused("fan-outs", ledger => ledger.Sections[1] = null!);
        Refused("fan-outs", ledger => ledger.Sections[0].BlobId = Guid.Empty);
        Refused("fan-outs", ledger => ledger.Sections[0].Sha256 = "x");
        Refused("fan-outs", ledger => ledger.Sections[1].Entries = 0);
        Refused("fan-outs", ledger => ledger.Sections = Ledger(7).Sections.Concat(Ledger(1).Sections).ToList());
        Refused("seed", ledger => ledger.Seed = "");
        Refused("seed", ledger => ledger.Seed = "x");
        Refused("seed", ledger => ledger.Sections.RemoveRange(1, 2));
    }

    #endregion

    #region Tools

    /// <summary>A ledger with the first fan-outs taken in, one after another: the third of them had nothing to send.</summary>
    private static ProofLedgerData Ledger(int sections)
    {
        return new ProofLedgerData
        {
            Version = ControllerBuildInfo.VERSION,
            ItemsBlobId = Guid.NewGuid(),
            Options = ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData()),
            Seed = sections > 1 ? ProofRunRows.Digest("seed") : "",
            Sections = [.. ProofFanOut.ALL.Take(sections).Select(fanOut => fanOut.Place == 2
                ? new ProofLedgerSectionData { Word = fanOut.Word }
                : new ProofLedgerSectionData
                {
                    Word = fanOut.Word, Packages = 2, Entries = 5, Results = 3, Rejected = [ProofCountData.Of(ProofRunRefusals.CONTENT, 1)], BlobId = Guid.NewGuid(), Sha256 = ProofRunRows.Digest(fanOut.Word), Bytes = 9
                })]
        };
    }

    /// <summary>A whole file of a ledger that was changed before it was written, its digest right.</summary>
    private void Refused(string why, Action<ProofLedgerData> change)
    {
        var ledger = Ledger(3);
        change(ledger);
        var image = MemoryPackSerializer.Serialize(ledger);
        File.WriteAllBytes(m_path, [.. "WPRL"u8, ProofLedgerFile.VERSION, 0, 0, 0, .. SHA256.HashData(image), .. image]);

        Assert.That(() => ProofLedgerFile.Read(m_path), Throws.InvalidOperationException.With.Message.Contains(why));
    }

    #endregion
}
