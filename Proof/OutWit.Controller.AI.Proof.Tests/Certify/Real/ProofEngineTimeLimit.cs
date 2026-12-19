using System.Collections.Concurrent;
using System.Reflection;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Certify.Real;

/// <summary>
/// The local host of the engine's SDK ends a job whose activities start after 300 seconds; a server's host does not.
/// A replay with Lean takes longer than that on a build runner, so for one job the tests take that bound away, as the
/// server runs it: the job's own timer of the SDK's processing manager, found by its kind (the packed SDK's members are
/// renamed), is told never to fire. A
/// version of the SDK that keeps no such timer fails the test by name, never silently.
/// </summary>
internal static class ProofEngineTimeLimit
{
    #region Constants

    private const BindingFlags MEMBERS = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    #endregion

    #region Functions

    /// <summary>
    /// Takes the SDK's bound away from a job that was started: waits for the job's timer to be made, then stops it.
    /// </summary>
    /// <param name="engine">The engine the job runs on.</param>
    /// <param name="jobId">The job.</param>
    /// <param name="patience">How long the timer may take to be made.</param>
    /// <returns>A task that ends when the timer is stopped.</returns>
    public static async Task LiftAsync(IWitEngine engine, Guid jobId, TimeSpan patience)
    {
        var timers = Timers(engine);
        var deadline = DateTime.UtcNow + patience;
        while (DateTime.UtcNow < deadline)
        {
            if (timers.TryGetValue(jobId, out var timer))
            {
                timer.CancelAfter(Timeout.InfiniteTimeSpan);
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }

        Assert.Fail("the engine's SDK made no timer for the job: the bound of a local job could not be taken away");
    }

    #endregion

    #region Tools

    /// <summary>The SDK's timers of its jobs: the processing manager's table of a job's cancellation by its id.</summary>
    internal static ConcurrentDictionary<Guid, CancellationTokenSource> Timers(IWitEngine engine)
    {
        // The SDK's members are renamed when it is packed: the manager is found by what it is, never by its name.
        var manager = engine.GetType().GetFields(MEMBERS).Select(field => field.GetValue(engine))
            .Concat(engine.GetType().GetProperties(MEMBERS).Where(property => property.GetIndexParameters().Length == 0).Select(property => property.GetValue(engine)))
            .OfType<IWitProcessingManager>().FirstOrDefault();
        Assert.That(manager, Is.Not.Null, "the engine's SDK has a processing manager");

        var table = manager!.GetType().GetFields(MEMBERS).Select(field => field.GetValue(manager)).OfType<ConcurrentDictionary<Guid, CancellationTokenSource>>().FirstOrDefault();
        Assert.That(table, Is.Not.Null, "the SDK's processing manager keeps a timer for each job");
        return table!;
    }

    #endregion
}
