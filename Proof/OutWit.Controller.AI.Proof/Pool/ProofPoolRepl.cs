using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// One pooled process: the read-eval-print loop started in a process tree of its own (a Job
/// Object on Windows, a process group on Linux and macOS, below normal priority), in a folder of
/// its own that is its home and holds the file of the nonce; the profile imported once, and the
/// process held to show that it was (<see cref="ProofLeanProbe"/>); then one item after another.
/// Each item is given a nonce of its own, written to that file before the item's command (the
/// process reads it at the item's report), and is watched until its answer under the item's hard
/// cap and five seconds, the pool's memory cap and a cancel. It holds a share of the machine
/// (<see cref="ProofDegreeAdmission"/>) from before it starts until it has ended. Ended, its whole
/// tree ends, its folder is removed and its share is given back.
/// </summary>
internal sealed class ProofPoolRepl : IDisposable
{
    #region Constants

    /// <summary>The name of the file the nonce of each item is written to, in the process's folder.</summary>
    public const string NONCE_FILE = "nonce";

    private const string NOT_SHOWN = "after its import the process did not show the profile: ";

    private static readonly TimeSpan POLL = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan SAMPLE = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan DRAIN = TimeSpan.FromSeconds(10);
    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Fields

    private readonly ProofProcessTree m_tree;
    private readonly ProofPoolReplAnswers m_answers = new();
    private readonly ProofProcessTail m_tail = new(ProofProcessRequest.DEFAULT_ERROR_TAIL);
    private readonly Task m_output;
    private readonly Task m_errors;
    private readonly string m_folder;
    private readonly ProofCheckRoots m_roots;
    private readonly string m_nonceFile;
    private readonly long m_memoryCap;
    private readonly ProofDegreeShare m_share;
    private int m_env = -1;
    private bool m_disposed;

    #endregion

    #region Constructors

    private ProofPoolRepl(ProofProcessTree tree, string folder, ProofCheckRoots roots, string nonceFile, long memoryCap, ProofDegreeShare share)
    {
        m_tree = tree;
        m_share = share;
        m_folder = folder;
        m_roots = roots;
        m_nonceFile = nonceFile;
        m_memoryCap = memoryCap;

        // A long-lived process says more than one run's bound over its life: each answer is bounded instead.
        var lines = new ProofProcessLines(m_answers, ProofProcessRequest.DEFAULT_LINE_CAP, long.MaxValue);
        m_output = Task.Factory.StartNew(() => lines.Pump(tree.Output), TaskCreationOptions.LongRunning);
        m_errors = Task.Factory.StartNew(() => m_tail.Pump(tree.Errors), TaskCreationOptions.LongRunning);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Starts the pooled program in a folder of its own, which is made and holds nothing else,
    /// once the admission has given it a share of the machine (it waits for one).
    /// </summary>
    /// <param name="setup">The toolchain, the search path and the pooled program.</param>
    /// <param name="folder">The process's folder.</param>
    /// <param name="memoryCap">The memory cap of the process's tree, in bytes; 0: none.</param>
    /// <param name="admission">The admission the process takes its share from.</param>
    /// <param name="token">Cancels the wait for a share.</param>
    /// <returns>The process, which has imported nothing yet.</returns>
    /// <exception cref="ProofProcessStartException">No share was given (the machine can never hold one, the package begins no import any more, or the wait was cancelled), or the program could not be started.</exception>
    /// <exception cref="IOException">The folder could not be made.</exception>
    public static ProofPoolRepl Start(ProofLeanSetup setup, string folder, long memoryCap, ProofDegreeAdmission admission, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(admission);

        var share = setup.EnterImport(admission, token);
        if (!share.IsAdmitted)
            throw new ProofProcessStartException("No share of the machine was given: " + share.Reason);

        try
        {
            Directory.CreateDirectory(folder);
        }
        catch
        {
            share.Dispose();
            throw;
        }

        var nonceFile = Path.Combine(folder, NONCE_FILE);
        try
        {
            var tree = ProofProcessTree.Start(new ProofProcessRequest
            {
                Program = setup.Repl,
                Arguments = setup.ReplArguments,
                Folder = folder,
                Environment = ProofLeanEnvironment.ForPool(setup, folder, nonceFile),
                WallCap = TimeSpan.MaxValue,
                MemoryCap = memoryCap,
                Input = true
            });
            return new ProofPoolRepl(tree, folder, ProofCheckRoots.For(setup, "", folder), nonceFile, memoryCap, share);
        }
        catch (ProofProcessStartException)
        {
            share.Dispose();
            Remove(folder);
            throw;
        }
    }

    /// <summary>
    /// Imports a header into the process's first environment, which every item then runs in, and
    /// asks the process there for what only the profile and the controller's own module give: the
    /// loop answers an import that failed as it answers one that did not (<see cref="ProofLeanProbe"/>).
    /// </summary>
    /// <param name="header">The import lines.</param>
    /// <param name="cap">The wall-clock cap of the import, with the question after it.</param>
    /// <param name="token">Cancels the import.</param>
    /// <returns>How the import ended: <see cref="ProofPoolEnding.Answered"/> when the process has shown the profile and the module.</returns>
    public ProofPoolAttempt Import(string header, TimeSpan cap, CancellationToken token)
    {
        Header = header;
        if (!GiveNonce(out var nonce, out var problem))
            return new ProofPoolAttempt { Ending = ProofPoolEnding.NotSent, Said = problem };

        var watch = Stopwatch.StartNew();
        var ending = Exchange(ProofPoolReplProtocol.Import(header), cap, token, null, out var text);
        if (ending != ProofPoolEnding.Answered)
            return new ProofPoolAttempt { Ending = ending, Seconds = watch.Elapsed.TotalSeconds, Said = m_tail.Text };

        var output = new ProofLeanOutput(0, m_roots);
        var answer = ProofPoolReplProtocol.Read(text, 0, output);
        var seconds = watch.Elapsed.TotalSeconds;
        if (answer.Kind == ProofPoolReplKind.Refused)
            return new ProofPoolAttempt { Ending = ProofPoolEnding.Refused, Seconds = seconds, Said = answer.Said };

        if (answer.Kind != ProofPoolReplKind.Answer || output.Unreadable > 0)
            return new ProofPoolAttempt { Ending = ProofPoolEnding.Unreadable, Seconds = seconds };

        if (output.Errors > 0)
            return new ProofPoolAttempt { Ending = ProofPoolEnding.Undetermined, Seconds = seconds, Said = output.ErrorMessages.FirstOrDefault()?.Text ?? "" };

        var left = cap - watch.Elapsed;
        ending = Exchange(ProofPoolReplProtocol.Command(ProofLeanProbe.Question(), answer.Env), left > ProofLeanItem.GRACE ? left : ProofLeanItem.GRACE, token, null, out text);
        seconds = watch.Elapsed.TotalSeconds;
        if (ending != ProofPoolEnding.Answered)
            return new ProofPoolAttempt { Ending = ending, Seconds = seconds, Said = m_tail.Text };

        var shown = new ProofLeanOutput(ProofLeanProbe.QUESTION_LINE, m_roots);
        var said = ProofPoolReplProtocol.Read(text, 0, shown);
        if (said.Kind != ProofPoolReplKind.Answer || !ProofLeanProbe.IsShown(shown, nonce))
            return new ProofPoolAttempt { Ending = ProofPoolEnding.Undetermined, Seconds = seconds, Said = NOT_SHOWN + (shown.ErrorMessages.FirstOrDefault()?.Text ?? said.Said) };

        m_env = answer.Env;
        m_share.Imported();
        PrivateAfterImport = SamplePrivate();
        return new ProofPoolAttempt { Ending = ProofPoolEnding.Answered, Seconds = seconds, Private = PrivateAfterImport };
    }

    /// <summary>
    /// Asks the process for one item: its nonce written, its command written, its answer awaited
    /// and read. The process must have imported the item's header.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="sent">Called once the command is written, when the process holds the item; null: nothing.</param>
    /// <param name="token">Cancels the item.</param>
    /// <returns>How the turn ended, and the result when the answer was read.</returns>
    /// <exception cref="InvalidOperationException">The process has imported nothing.</exception>
    public ProofPoolAttempt Ask(ProofLeanItem item, Action? sent, CancellationToken token)
    {
        if (m_env < 0)
            throw new InvalidOperationException("The pooled process has imported nothing.");

        if (!GiveNonce(out var nonce, out var problem))
            return new ProofPoolAttempt { Ending = ProofPoolEnding.NotSent, Said = problem };

        var watch = Stopwatch.StartNew();
        var command = ProofPoolReplProtocol.Command(ProofPoolReplProtocol.Body(item), m_env);
        var ending = Exchange(command, item.WallCap, token, sent, out var text);
        var seconds = watch.Elapsed.TotalSeconds;
        if (ending != ProofPoolEnding.Answered)
            return new ProofPoolAttempt { Ending = ending, Seconds = seconds, Said = ending == ProofPoolEnding.Exited ? m_tail.Text : "" };

        Served++;
        var output = new ProofLeanOutput(item.Assembly.Report.First, m_roots);
        var answer = ProofPoolReplProtocol.Read(text, item.ImportLines, output);
        if (answer.Kind == ProofPoolReplKind.Refused)
            return new ProofPoolAttempt { Ending = ProofPoolEnding.Refused, Seconds = seconds, Said = answer.Said };

        if (answer.Kind != ProofPoolReplKind.Answer)
            return new ProofPoolAttempt { Ending = ProofPoolEnding.Unreadable, Seconds = seconds };

        var memory = SamplePrivate();
        var cost = new ProofProcessResult { Ending = ProofProcessEnding.Exited, Seconds = seconds, PeakMemory = memory, OutputBytes = text.Length };
        var result = ProofCheckClassifier.ClassifyAnswer(item, cost, output, nonce);
        var answered = result.Execution == ProofCheckExecution.Completed;
        return new ProofPoolAttempt { Ending = answered ? ProofPoolEnding.Answered : ProofPoolEnding.Undetermined, Result = result, Seconds = seconds, Private = memory };
    }

    /// <summary>Whether the process has ended. Never blocks.</summary>
    /// <returns>True when it has.</returns>
    public bool HasExited()
    {
        return m_tree.HasExited();
    }

    /// <summary>What the process alone holds now, in bytes (<see cref="ProofProcessTree.SamplePrivate"/>).</summary>
    /// <returns>The bytes; 0 when unknown.</returns>
    public long SamplePrivate()
    {
        return m_tree.SamplePrivate();
    }

    /// <summary>Ends the process's whole tree, removes its folder and gives its share back. Never throws.</summary>
    public void Dispose()
    {
        if (m_disposed)
            return;

        m_disposed = true;
        m_tree.Kill();
        if (!Task.WaitAll([m_output, m_errors], DRAIN))
        {
            m_tree.Output.Dispose();
            m_tree.Errors.Dispose();
            Task.WaitAll([m_output, m_errors], DRAIN);
        }

        m_tree.Dispose();
        Remove(m_folder);
        m_share.Dispose();
    }

    #endregion

    #region Tools

    /// <summary>Writes a fresh nonce to the file the process reads it from; false, with why, when it could not be written.</summary>
    private bool GiveNonce(out string nonce, out string problem)
    {
        nonce = RandomNumberGenerator.GetHexString(32, lowercase: true);
        problem = "";
        try
        {
            File.WriteAllText(m_nonceFile, nonce, UTF8);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            problem = exception.Message;
            return false;
        }
    }

    /// <summary>
    /// Writes a command and waits for its answer: until the answer, the end of the process, the
    /// memory cap, a cancel or the wall-clock cap, whichever comes first. The command is written
    /// on a thread of its own, so that a process that does not read cannot hold the watch. The share
    /// is told at every sample what the process holds: while it imports, other imports wait for that.
    /// </summary>
    private ProofPoolEnding Exchange(string command, TimeSpan cap, CancellationToken token, Action? sent, out string text)
    {
        text = "";
        var input = m_tree.Input;
        if (input == null)
            return ProofPoolEnding.NotSent;

        var bytes = UTF8.GetBytes(command + "\n\n");
        var watch = Stopwatch.StartNew();
        var writing = Task.Run(() => Write(input, bytes));
        var written = false;
        var nextSample = TimeSpan.Zero;
        while (true)
        {
            if (!written && writing.IsCompleted)
            {
                if (!writing.Result)
                    return m_tree.HasExited() ? Ended() : ProofPoolEnding.NotSent;

                written = true;
                sent?.Invoke();
            }

            if (written)
            {
                if (m_answers.TryTake(POLL, out var answer))
                {
                    text = answer;
                    return ProofPoolEnding.Answered;
                }
            }
            else
            {
                writing.Wait(POLL);
            }

            if (m_tree.HasExited())
                return Ended();

            if (token.IsCancellationRequested)
                return ProofPoolEnding.Cancelled;

            var now = watch.Elapsed;
            if (now >= nextSample && (m_memoryCap > 0 || m_env < 0))
            {
                nextSample = now + SAMPLE;
                var memory = m_tree.SampleMemory();
                m_share.Sampled(memory);
                if (m_memoryCap > 0 && (m_tree.MemoryCapActed || memory > m_memoryCap))
                    return ProofPoolEnding.MemoryCapped;
            }

            if (now >= cap)
                return ProofPoolEnding.TimedOut;
        }
    }

    /// <summary>How a process that has ended ended: at the memory cap the platform held, or by itself.</summary>
    private ProofPoolEnding Ended()
    {
        return m_tree.MemoryCapActed ? ProofPoolEnding.MemoryCapped : ProofPoolEnding.Exited;
    }

    private static bool Write(Stream input, byte[] bytes)
    {
        try
        {
            input.Write(bytes);
            input.Flush();
            return true;
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            return false;
        }
    }

    private static void Remove(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A folder the system still holds is left to the pool's own folder, which its owner removes.
        }
    }

    #endregion

    #region Properties

    /// <summary>The process's number on the machine.</summary>
    public int Id => m_tree.Id;

    /// <summary>The header the process imported; empty before.</summary>
    public string Header { get; private set; } = "";

    /// <summary>How many items the process answered.</summary>
    public int Served { get; private set; }

    /// <summary>What the process alone held right after its import, in bytes.</summary>
    public long PrivateAfterImport { get; private set; }

    /// <summary>The end of what the process wrote on its standard error.</summary>
    public string ErrorTail => m_tail.Text;

    #endregion
}
