using System.Text;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A whole run without an engine: the functions the server's activities call, one after another as the script does,
/// and between them a pool of machines whose rows the test writes short (<see cref="ProofRunRecords"/>). Without a
/// word from the test a machine is honest: every item is accepted with an export of its own, every challenge has its
/// own, and every confirmation confirms. A <c>?</c> behind a word, as in the records: the platform did not say the package
/// of the answer that holds it.
/// </summary>
internal sealed class ProofRunDrive
{
    #region Fields

    private readonly ProofRunRig m_rig;

    /// <summary>Whether a word of the answer that is being made says the platform did not say its package.</summary>
    private bool m_unsaid;

    #endregion

    #region Constructors

    /// <summary>Makes a run.</summary>
    /// <param name="rig">The server's side.</param>
    public ProofRunDrive(ProofRunRig rig)
    {
        m_rig = rig;
    }

    #endregion

    #region Functions

    /// <summary>Stores an item set.</summary>
    /// <param name="lines">Its lines.</param>
    /// <returns>The blob.</returns>
    public Task<Guid> SetAsync(IEnumerable<string> lines)
    {
        return m_rig.Blobs.UploadBytesAsync(Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n"))), "items.jsonl");
    }

    /// <summary>The lines of a set: every item with a challenge of its own unless the test shares them.</summary>
    /// <param name="items">How many.</param>
    /// <param name="attempts">How many items stand one after another at one challenge.</param>
    /// <param name="refused">The rows the set's reader refuses.</param>
    /// <returns>The lines.</returns>
    public static IEnumerable<string> Lines(int items, int attempts = 1, params int[] refused)
    {
        return Enumerable.Range(0, items).Select(row => refused.Contains(row) ? "{" : ProofItemSets.Line($"i{row}", "", $"theorem t{row / attempts} : True := by sorry", "by trivial"));
    }

    /// <summary>
    /// Runs a run up to a fan-out.
    /// </summary>
    /// <param name="items">The set.</param>
    /// <param name="last">The last fan-out that is sent and taken in; null: every one.</param>
    /// <returns>The ledger.</returns>
    public async Task<Guid> RunAsync(Guid items, ProofFanOut? last = null)
    {
        await Step("Begin", async () => Run = await m_rig.BeginAsync(items));
        foreach (var fanOut in ProofFanOut.ALL.Take((last ?? ProofFanOut.ALL[^1]).Place + 1))
        {
            await Step(fanOut == ProofFanOut.ITEMS ? "Split" : $"Plan {fanOut.Word}", async () => Sent[fanOut] = fanOut == ProofFanOut.ITEMS
                ? (await ProofSplit.RunAsync(await m_rig.Blobs.GetLocalPathAsync(items), m_rig.Options, m_rig.Blobs, m_rig.Folder)).Packages
                : await ProofPlan.RunAsync(Run, fanOut, m_rig.Call));
            if (Unsent.Contains(fanOut))
                Sent[fanOut] = [];

            Sections[fanOut] = await AnswerAsync(fanOut, Sent[fanOut]);
        }

        return Run;
    }

    /// <summary>
    /// The run once more, as it would have been had the same answers come in another order: nothing is asked of a
    /// machine again, and the seed of the samples is the first run's.
    /// </summary>
    /// <param name="items">The set.</param>
    /// <param name="order">The order the results arrive in.</param>
    /// <returns>The ledger.</returns>
    public async Task<Guid> AgainAsync(Guid items, Random order)
    {
        var seed = (await ProofLedger.OpenAsync(Run, m_rig.Blobs)).Data.Seed;
        var run = await m_rig.BeginAsync(items);
        foreach (var fanOut in ProofFanOut.ALL)
        {
            (run, _) = await m_rig.TakeAsync(run, fanOut, Sent[fanOut], [.. Returned[fanOut].OrderBy(_ => order.Next())]);
            if (fanOut != ProofFanOut.REPAIRS)
                continue;

            var ledger = await ProofLedger.OpenAsync(run, m_rig.Blobs);
            ledger.Data.Seed = seed;
            run = await ledger.StoreAsync(m_rig.Folder);
        }

        return run;
    }

    /// <summary>Settles the run as the activity does, and reads its documents.</summary>
    /// <param name="run">The ledger; null: the run's own.</param>
    /// <returns>The documents, held to their schemas and to each other.</returns>
    public async Task<ProofSettledRun> SettleAsync(Guid? run = null)
    {
        return await ProofSettledRun.ReadAsync(await ProofSettle.RunAsync(run ?? Run, m_rig.Call), m_rig.Blobs);
    }

    /// <summary>What a fan-out sent, package by package.</summary>
    /// <typeparam name="T">What an entry is.</typeparam>
    /// <param name="fanOut">The fan-out.</param>
    /// <returns>The entries of every package.</returns>
    public List<List<T>> Entries<T>(ProofFanOut fanOut) where T : class
    {
        return [.. Sent[fanOut].Select(package => m_rig.Entries<T>(package, fanOut.Entries))];
    }

    /// <summary>The items a fan-out sent.</summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <returns>Their indices, sorted.</returns>
    public IEnumerable<int> ItemsOf(ProofFanOut fanOut)
    {
        return Entries<ProofItemData>(fanOut).SelectMany(package => package).Select(item => item.Index).Order();
    }

    #endregion

    #region Tools

    /// <summary>The pool's answers to a fan-out, taken in.</summary>
    private async Task<ProofLedgerSectionData> AnswerAsync(ProofFanOut fanOut, IReadOnlyList<ProofBatchData> packages)
    {
        var results = new List<ProofResultBatchData>();
        foreach (var (package, place) in packages.Select((package, place) => (package, place)))
        {
            for (var copy = 0; copy < Math.Min(fanOut.Copies, Machines) + More(fanOut, place); copy++)
            {
                if (Lost(fanOut, place, copy))
                    continue;

                m_unsaid = false;
                var result = fanOut.Entries switch
                {
                    ProofPackageKind.Challenges => await RowsAsync<ProofChallengeEntryData, ProofChallengeRowData>(fanOut, package, entry => ProofRunRecords.Challenge(Word(Challenge(fanOut, entry, copy) ?? $"e of {entry.Key}"),
                        entry, package.Ticket, m_rig.Options)),
                    ProofPackageKind.Confirmations => await RowsAsync<ProofConfirmEntryData, ProofConfirmRowData>(fanOut, package, entry => ProofRunRecords.Confirm(Word(Confirm(fanOut, entry, copy) ?? "y"), entry,
                        package.Ticket)),
                    _ => await RowsAsync<ProofItemData, ProofCheckRowData>(fanOut, package, item => Row(fanOut, item, copy, package.Ticket))
                };

                results.Add(IsBound && !m_unsaid ? ProofRunRig.Bound(package, result) : result);
            }
        }

        if (Arrival is { } arrival)
            results = [.. results.OrderBy(_ => arrival.Next())];

        Returned[fanOut] = results;
        ProofLedgerSectionData section = null!;
        await Step($"Take {fanOut.Word}", async () => (Run, section) = await m_rig.TakeAsync(Run, fanOut, packages, results));
        return section;
    }

    private ProofCheckRowData Row(ProofFanOut fanOut, ProofItemData item, int copy, string ticket)
    {
        var row = ProofRunRecords.Check(Word(Item(fanOut, item.Index, copy) ?? $"a{item.Index}"), item, ticket);
        if (Message.Length > 0 && row.Row.Error is { } error)
            error.Message = Message;

        return row;
    }

    /// <summary>The word without the sign that the platform did not say the package of its answer, which is noted.</summary>
    private string Word(string word)
    {
        if (!word.EndsWith('?'))
            return word;

        m_unsaid = true;
        return word[..^1];
    }

    private Task<ProofResultBatchData> RowsAsync<TEntry, TRow>(ProofFanOut fanOut, ProofBatchData package, Func<TEntry, TRow> row) where TEntry : class where TRow : class
    {
        return m_rig.AnswerAsync(fanOut.Rows, package.Ticket, m_rig.Entries<TEntry>(package, fanOut.Entries).Select(row).ToList());
    }

    #endregion

    #region Properties

    /// <summary>What runs each of the server's activities, told its name: a test can measure them.</summary>
    public Func<string, Func<Task>, Task> Step { get; set; } = (_, work) => work();

    /// <summary>The machines of the pool: a package goes to as many of them as it is asked for, or to all.</summary>
    public int Machines { get; set; } = 3;

    /// <summary>Whether the platform says the package of every result.</summary>
    public bool IsBound { get; set; } = true;

    /// <summary>The order the results arrive in; null: as they were made.</summary>
    public Random? Arrival { get; set; }

    /// <summary>What a machine answers to an item: the fan-out, the index, which of the package's machines it is; null: honest.</summary>
    public Func<ProofFanOut, int, int, string?> Item { get; set; } = (_, _, _) => null;

    /// <summary>The message of every error; empty: a short one.</summary>
    public string Message { get; set; } = "";

    /// <summary>What a machine answers to a challenge.</summary>
    public Func<ProofFanOut, ProofChallengeEntryData, int, string?> Challenge { get; set; } = (_, _, _) => null;

    /// <summary>What a machine answers to a confirmation.</summary>
    public Func<ProofFanOut, ProofConfirmEntryData, int, string?> Confirm { get; set; } = (_, _, _) => null;

    /// <summary>Whether a machine's answer to a package never comes.</summary>
    public Func<ProofFanOut, int, int, bool> Lost { get; set; } = (_, _, _) => false;

    /// <summary>The fan-outs whose packages never reach the script: its variable kept the empty collection it had.</summary>
    public HashSet<ProofFanOut> Unsent { get; } = [];

    /// <summary>How many answers more than were asked for come for a package.</summary>
    public Func<ProofFanOut, int, int> More { get; set; } = (_, _) => 0;

    /// <summary>The ledger so far.</summary>
    public Guid Run { get; private set; }

    /// <summary>What every fan-out sent.</summary>
    public Dictionary<ProofFanOut, IReadOnlyList<ProofBatchData>> Sent { get; } = [];

    /// <summary>What came back for every fan-out.</summary>
    public Dictionary<ProofFanOut, IReadOnlyList<ProofResultBatchData>> Returned { get; } = [];

    /// <summary>What every fan-out came to.</summary>
    public Dictionary<ProofFanOut, ProofLedgerSectionData> Sections { get; } = [];

    #endregion
}
