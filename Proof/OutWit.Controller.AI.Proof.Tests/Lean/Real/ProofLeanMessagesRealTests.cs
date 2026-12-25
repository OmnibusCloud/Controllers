using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// A message of Lean's that names the machine's folders, kept as the controller keeps it: an item
/// run where the controller's own module is not on the search path makes Lean list every folder
/// it searched (the toolchain's, the profile's) in its error on the import line; the error kept is
/// that list with each folder's token, no absolute path, no user name. Runs on the build server.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofLeanGoldenTests.FRESH)]
[NonParallelizable]
public sealed class ProofLeanMessagesRealTests
{
    #region Message Tests

    [Test]
    public void AnImportThatFailsNamesNoFolderOfTheMachineTest()
    {
        var profile = ProofLeanData.RequireProfile();
        var item = ProofLeanFixtures.Item();
        var folder = Path.Combine(ProofLeanData.Work(), "messages", "import");
        var run = new ProofLeanItem { Folder = folder, Assembly = item.Assembly, ImportLines = item.ImportLines, HardCap = ProofLeanData.HardCap() };

        var result = ProofLeanRun.Check(profile, run, admission: ProofLeanData.Admission());
        TestContext.Out.WriteLine($"{ProofCheckWords.Of(result.Execution)}, {result.Cause}: {result.FirstError}");
        var leaks = ProofLeanGoldenExports.Leaks([("the import", result.FirstError)], [profile.Root, profile.Profile, folder, .. profile.SearchPath]);
        ProofLeanGolden.Remove(folder);

        Assert.Multiple(() =>
        {
            Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.ProfileNotLoaded));
            Assert.That(result.FirstError, Does.Contain(ProofCheckRoots.TOOLCHAIN).Or.Contain(ProofCheckRoots.PROFILE), "the folders searched are named by their tokens");
            Assert.That(leaks, Is.Empty);
            Assert.That(result.FirstError, Has.Length.LessThanOrEqualTo(ProofCheckMessages.CAP));
        });
    }

    #endregion
}
