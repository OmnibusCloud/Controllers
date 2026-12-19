namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>Holds what leaves a node, and its log, to naming no folder, no user and no machine.</summary>
internal static class ProofNodeLeaks
{
    #region Constants

    /// <summary>A name shorter than this stands in ordinary words.</summary>
    private const int LEAST_NAME = 4;

    #endregion

    #region Functions

    /// <summary>
    /// Says where a text names the machine.
    /// </summary>
    /// <param name="folder">The folder the work was done in.</param>
    /// <param name="texts">The texts.</param>
    public static void AssertNone(string folder, IEnumerable<string?> texts)
    {
        var names = new[]
        {
            folder, folder.Replace('\\', '/'), Path.GetFileName(folder),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Path.GetTempPath().TrimEnd('\\', '/'),
            Environment.MachineName, Environment.UserName
        }.Where(name => name.Length >= LEAST_NAME).ToList();

        foreach (var text in texts)
        {
            foreach (var name in names)
                Assert.That(text ?? "", Does.Not.Contain(name).IgnoreCase);
        }
    }

    #endregion
}
