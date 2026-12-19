namespace OutWit.Controller.AI.Proof.Live.Tests;

[TestFixture]
public sealed class ProofLiveEnvironmentTests
{
    #region Constants

    private const string KEY = "wit_sk_not-a-real-key";

    #endregion

    #region Read Tests

    [TestCase("https://server.example", "https://identity.example")]
    [TestCase("http://localhost:5000", "http://127.0.0.1:5001")]
    [TestCase("http://[::1]:5000", "https://identity.example")]
    public void ReadTakesAnAddressTheKeyMayGoToTest(string server, string identity)
    {
        var environment = ProofLiveEnvironment.Read(Variables(server, identity, KEY), out var error);

        Assert.That(error, Is.Null);
        Assert.That(environment!.Server, Is.EqualTo(server));
        Assert.That(environment.Key, Is.EqualTo(KEY));
    }

    [TestCase("http://server.example", "https://identity.example", ProofLiveEnvironment.SERVER_VARIABLE)]
    [TestCase("https://server.example", "http://10.0.0.5", ProofLiveEnvironment.IDENTITY_VARIABLE)]
    [TestCase("server.example", "https://identity.example", ProofLiveEnvironment.SERVER_VARIABLE)]
    public void ReadRefusesAnAddressTheKeyMayNotGoToByTheVariablesNameTest(string server, string identity, string variable)
    {
        var environment = ProofLiveEnvironment.Read(Variables(server, identity, KEY), out var error);

        Assert.That(environment, Is.Null);
        Assert.That(error, Does.Contain(variable).And.Not.Contain(variable == ProofLiveEnvironment.SERVER_VARIABLE ? server : identity));
        Assert.That(error, Does.Not.Contain(KEY));
    }

    [Test]
    public void ReadNamesEveryVariableThatIsNotSetAndNeverAValueTest()
    {
        var environment = ProofLiveEnvironment.Read(Variables(null, " ", KEY), out var error);

        Assert.That(environment, Is.Null);
        Assert.That(error, Does.Contain(ProofLiveEnvironment.SERVER_VARIABLE).And.Contain(ProofLiveEnvironment.IDENTITY_VARIABLE));
        Assert.That(error, Does.Not.Contain(ProofLiveEnvironment.KEY_VARIABLE).And.Not.Contain(KEY));
    }

    #endregion

    #region Names Tests

    [Test]
    public void NamesAreTheListedOnesAndThisMachinesEachOnceTest()
    {
        var names = ProofLiveEnvironment.Names(name => name == ProofLiveEnvironment.NAMES_VARIABLE ? "lab-node-a; LAB-NODE-A , other-box,," : null, "this-box");

        Assert.That(names, Is.EqualTo(new[] { "lab-node-a", "other-box", "this-box" }));
    }

    [Test]
    public void NamesAreThisMachinesAloneWhenNoneAreListedTest()
    {
        Assert.That(ProofLiveEnvironment.Names(_ => null, "this-box"), Is.EqualTo(new[] { "this-box" }));
    }

    #endregion

    #region Tools

    private static Func<string, string?> Variables(string? server, string? identity, string? key)
    {
        return name => name switch
        {
            ProofLiveEnvironment.SERVER_VARIABLE => server,
            ProofLiveEnvironment.IDENTITY_VARIABLE => identity,
            ProofLiveEnvironment.KEY_VARIABLE => key,
            _ => null
        };
    }

    #endregion
}
