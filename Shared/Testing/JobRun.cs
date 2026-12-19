using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Testing;

/// <summary>
/// One run of a script in the engine, as a test looks at it: what it traced, in the order the
/// traces came, how far it got, and how it ended. A test that cares for the moment of a pause or
/// a cancel ties it to a trace of the job (<see cref="On"/>), never to the clock: a machine under
/// load is then slower and not wrong.
/// </summary>
internal sealed class JobRun
{
    #region Fields

    private readonly ManualResetEventSlim m_finished = new(false);

    private readonly List<string> m_messages = new();

    private readonly List<double> m_progress = new();

    private readonly Dictionary<string, Action<IWitProcessingTask>> m_reactions = new(StringComparer.Ordinal);

    private readonly IWitProcessingTask m_task;

    #endregion

    #region Constructors

    private JobRun(IWitJob job)
    {
        Job = job;

        m_task = WitEngineSdk.Instance.ScheduleProcessing(job);
        m_task.ProcessingStarted += _ => Started = true;
        m_task.ProcessingFinished += (_, _) => m_finished.Set();
        m_task.ProgressChanged += (_, progress) => Record(m_progress, progress);
        m_task.Trace += OnTrace;
    }

    #endregion

    #region Functions

    /// <summary>Compiles a script into a run that has not started yet.</summary>
    /// <param name="script">The whole script.</param>
    /// <returns>The run.</returns>
    public static JobRun Of(string script)
    {
        return new JobRun(WitEngineSdk.Instance.Compile(script));
    }

    /// <summary>Makes a run of a compiled job that has not started yet.</summary>
    /// <param name="job">The job.</param>
    /// <returns>The run.</returns>
    public static JobRun Of(IWitJob job)
    {
        return new JobRun(job);
    }

    /// <summary>Puts statements into a job without parameters and makes a run of it that has not started yet.</summary>
    /// <param name="body">The statements of the job.</param>
    /// <returns>The run.</returns>
    public static JobRun OfBody(string body)
    {
        return Of($"Job:TestJob()\n{{\n{body}\n}}");
    }

    /// <summary>
    /// A reaction for <see cref="On"/>: cancels the job a moment later, when its next activity has
    /// begun. When the machine is slow the cancel comes before that activity, and the job ends the
    /// same way.
    /// </summary>
    /// <param name="task">The job's task.</param>
    public static void CancelSoon(IWitProcessingTask task)
    {
        Task.Delay(JobWaits.MOMENT).ContinueWith(_ => task.Cancel(), TaskScheduler.Default);
    }

    /// <summary>
    /// Does something when the job traces a message for the first time. What is done runs inside
    /// the trace, so the job's next activity has not begun yet.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="reaction">What to do with the job's task.</param>
    /// <returns>This run.</returns>
    public JobRun On(string message, Action<IWitProcessingTask> reaction)
    {
        m_reactions.Add(message, reaction);
        return this;
    }

    /// <summary>Starts the job.</summary>
    /// <param name="parameters">The job's parameters.</param>
    /// <returns>This run.</returns>
    public JobRun Start(params object[] parameters)
    {
        if (parameters.Length == 0)
            m_task.Run();
        else
            m_task.Run(parameters);

        return this;
    }

    /// <summary>Waits for the job's end and fails the test when it does not come.</summary>
    /// <returns>This run.</returns>
    public JobRun Finish()
    {
        m_finished.WaitHandle.WaitForJob();
        return this;
    }

    /// <summary>Waits for the job's end for a time of the test's own.</summary>
    /// <param name="limit">How long to wait.</param>
    /// <returns>True when the job has ended.</returns>
    public bool FinishesIn(TimeSpan limit)
    {
        return m_finished.Wait(limit);
    }

    /// <summary>Goes on with a paused job.</summary>
    public void Resume()
    {
        m_task.Resume();
    }

    /// <summary>Cancels the job.</summary>
    public void Cancel()
    {
        m_task.Cancel();
    }

    /// <summary>Waits until the job has traced a message and fails the test when it does not.</summary>
    /// <param name="message">The message.</param>
    public void WaitFor(string message)
    {
        if (!SpinWait.SpinUntil(() => Messages.Contains(message), JobWaits.LIMIT))
            Assert.Fail($"The job did not trace \"{message}\" in {JobWaits.LIMIT.TotalSeconds:F0} s. It traced: {string.Join(", ", Messages)}.");
    }

    private void OnTrace(IWitProcessingTask sender, string message)
    {
        Record(m_messages, message);

        Action<IWitProcessingTask>? reaction;
        lock (m_reactions)
            m_reactions.Remove(message, out reaction);

        reaction?.Invoke(sender);
    }

    private static void Record<T>(List<T> list, T value)
    {
        lock (list)
            list.Add(value);
    }

    private static IReadOnlyList<T> Copy<T>(List<T> list)
    {
        lock (list)
            return list.ToArray();
    }

    #endregion

    #region Properties

    /// <summary>The job, with its variables as they stand.</summary>
    public IWitJob Job { get; }

    /// <summary>True when the engine has said that the job started.</summary>
    public bool Started { get; private set; }

    /// <summary>What the job traced so far, in order.</summary>
    public IReadOnlyList<string> Messages => Copy(m_messages);

    /// <summary>The progress the job reported so far, in order.</summary>
    public IReadOnlyList<double> Progress => Copy(m_progress);

    /// <summary>How the job ended; fails the test before its end.</summary>
    public IWitProcessingStatus Status => m_task.Status ?? throw new InvalidOperationException("The job has not finished.");

    /// <summary>The result of the job.</summary>
    public WitProcessingResult Result => Status.Result;

    /// <summary>The value of a variable of the job.</summary>
    /// <param name="name">The variable.</param>
    public object? this[string name] => Job.Variables[name].Value;

    #endregion
}
