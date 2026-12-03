using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Adapters;

/// <summary>
/// The logger every adapter logs through: an exception is logged with its kind and its words and without the
/// folders they name, and a host's logger that throws loses the line and nothing else.
/// </summary>
[TestFixture]
public sealed class ProofLoggerGuardedTests
{
    #region Exception Tests

    [TestCase(@"Could not find file 'D:\Work Stuff\J Smith\cache\toolchain.tar'.", "Could not find file 'toolchain.tar'.")]
    [TestCase("Access to the path '/srv/people/j smith/store/lean' is denied.", "Access to the path 'lean' is denied.")]
    [TestCase("The process cannot access /srv/people/smith/rows.bin now", "The process cannot access rows.bin now")]
    [TestCase("The response ended prematurely.", "The response ended prematurely.")]
    [TestCase("it isn't there and it wasn't", "it isn't there and it wasn't")]
    public void AnExceptionsWordsKeepTheLastPartOfAPathTest(string message, string kept)
    {
        Assert.That(Logged(new IOException(message)), Does.Contain(kept).And.Contain(nameof(IOException)));
    }

    [Test]
    public void APathBelowTheUsersHomeIsCutTooTest()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var text = Logged(new InvalidOperationException("outside", new IOException($"no room for {Path.Combine(home, "client", "temp", "rows.bin")} now")));

        Assert.That(text, Does.Contain("no room for rows.bin now").And.Not.Contain(home).IgnoreCase.And.Not.Contain("client"));
    }

    [Test]
    public void AnExceptionIsLoggedWithWhereItWasThrownTest()
    {
        var text = Logged(Thrown());

        Assert.That(text, Does.Contain(nameof(Thrown)).And.Contain(nameof(FormatException)).And.Contain("a word of it"));
    }

    [Test]
    public void ALineWithoutAnExceptionIsTheLineTest()
    {
        var log = new ProofTestLogger();
        ProofLoggerGuarded.Wrap(log).LogInformation("Proof: {Count} rows", 3);

        Assert.That(log.Lines.Single(), Is.EqualTo((LogLevel.Information, "Proof: 3 rows")));
    }

    #endregion

    #region Host Tests

    [Test]
    public void ALoggerThatThrowsLosesTheLineAndNothingElseTest()
    {
        var logger = ProofLoggerGuarded.Wrap(new Throwing());
        var swallowed = ProofLoggerGuarded.Swallowed;

        Assert.Multiple(() =>
        {
            Assert.That(() => logger.LogWarning("a line"), Throws.Nothing);
            Assert.That(logger.IsEnabled(LogLevel.Warning), Is.False);
            Assert.That(logger.BeginScope("a scope"), Is.Null);
            Assert.That(ProofLoggerGuarded.Swallowed, Is.GreaterThanOrEqualTo(swallowed + 2));
        });
    }

    [Test]
    public void ALoggerIsWrappedOnceAndAHostWithoutOneGetsOneTest()
    {
        var logger = ProofLoggerGuarded.Wrap(new ProofTestLogger());

        Assert.Multiple(() =>
        {
            Assert.That(ProofLoggerGuarded.Wrap(logger), Is.SameAs(logger));
            Assert.That(() => ProofLoggerGuarded.Wrap(null).LogInformation("a line"), Throws.Nothing);
        });
    }

    #endregion

    #region Tools

    private static string Logged(Exception exception)
    {
        var log = new ProofTestLogger();
        ProofLoggerGuarded.Wrap(log).LogError(exception, "Proof: it failed");
        return log.Text;
    }

    private static Exception Thrown()
    {
        try
        {
            throw new FormatException("a word of it");
        }
        catch (FormatException exception)
        {
            return exception;
        }
    }

    private sealed class Throwing : ILogger
    {
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            throw new IndexOutOfRangeException();
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            throw new IndexOutOfRangeException();
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            throw new IndexOutOfRangeException();
        }
    }

    #endregion
}
