using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Live;

/// <summary>
/// The command line of the tool, read strictly: a verb, its positional arguments, options of the
/// form <c>--name value</c>, and the one flag <c>--allow-native</c>. An option the verb does not
/// take, an option given twice, an option without a value and a value of the wrong shape are
/// refused with a sentence, before anything is read or sent. The options of a run are named as
/// the run's options document names them (<c>--max-heartbeats</c> is <c>max_heartbeats</c>,
/// <c>--hard-cap</c> is <c>hard_cap_s</c>, ...); whether a number is in its range is the
/// controller's rule (<see cref="ProofCheckOptionsRules"/>, <see cref="ProofReplayOptionsRules"/>),
/// not this reader's.
/// </summary>
internal sealed class ProofLiveArguments
{
    #region Constants

    /// <summary>The folder the documents of a run, a replay or a fetch go to, the capabilities are saved in, or a preflight is saved in.</summary>
    public const string OUT = "--out";

    /// <summary>The one option that is a flag: it takes no value.</summary>
    public const string ALLOW_NATIVE = "--allow-native";

    private const string OPTION_PREFIX = "--";

    private static readonly string[] HELP = ["-h", "--help"];

    private static readonly IReadOnlyDictionary<string, (ProofLiveVerb Verb, int Inputs, string[] Options)> VERBS =
        new Dictionary<string, (ProofLiveVerb Verb, int Inputs, string[] Options)>(StringComparer.Ordinal)
        {
            ["diagnostics"] = (ProofLiveVerb.Diagnostics, 0, [OUT]),
            ["prepare"] = (ProofLiveVerb.Prepare, 0, [ProofLiveArgumentsOptions.PROFILE]),
            ["preflight"] = (ProofLiveVerb.Preflight, 1, [.. ProofLiveArgumentsOptions.CHECK, OUT]),
            ["run"] = (ProofLiveVerb.Run, 1, [.. ProofLiveArgumentsOptions.CHECK, OUT]),
            ["replay-preflight"] = (ProofLiveVerb.ReplayPreflight, 3, [.. ProofLiveArgumentsOptions.REPLAY, OUT]),
            ["replay"] = (ProofLiveVerb.Replay, 3, [.. ProofLiveArgumentsOptions.REPLAY, OUT]),
            ["fetch"] = (ProofLiveVerb.Fetch, 1, [OUT]),
            ["expect"] = (ProofLiveVerb.Expect, 2, [])
        };

    #endregion

    #region Constructors

    private ProofLiveArguments(ProofLiveVerb verb, string word, IReadOnlyList<string> inputs, IReadOnlyDictionary<string, string> values)
    {
        Verb = verb;
        Word = word;
        Inputs = inputs;
        Output = values.GetValueOrDefault(OUT);
        Profile = values.GetValueOrDefault(ProofLiveArgumentsOptions.PROFILE) ?? "";
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads a command line.
    /// </summary>
    /// <param name="args">The arguments after the program's name.</param>
    /// <param name="error">Why the command line was refused; null when it was read, or when help was asked for.</param>
    /// <returns>The command; null when it was refused or when help was asked for (then <paramref name="error"/> is null).</returns>
    public static ProofLiveArguments? Parse(IReadOnlyList<string> args, out string? error)
    {
        error = null;
        if (args.Count == 0)
        {
            error = "no verb was given";
            return null;
        }

        if (HELP.Contains(args[0]) || args[0] == "help")
            return null;

        if (!VERBS.TryGetValue(args[0], out var verb))
        {
            error = $"'{Shown(args[0])}' is not a verb of the tool";
            return null;
        }

        var inputs = new List<string>();
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 1; index < args.Count; index++)
        {
            var argument = args[index];
            if (HELP.Contains(argument))
                return null;

            if (!argument.StartsWith(OPTION_PREFIX, StringComparison.Ordinal))
            {
                inputs.Add(argument);
                continue;
            }

            if (!verb.Options.Contains(argument))
            {
                error = $"'{Shown(argument)}' is not an option of {args[0]}";
                return null;
            }

            if (values.ContainsKey(argument))
            {
                error = $"{argument} is given twice";
                return null;
            }

            if (argument == ALLOW_NATIVE)
            {
                values[argument] = "true";
                continue;
            }

            if (index + 1 >= args.Count || args[index + 1].StartsWith(OPTION_PREFIX, StringComparison.Ordinal))
            {
                error = $"{argument} needs a value";
                return null;
            }

            values[argument] = args[++index];
        }

        if (inputs.Count != verb.Inputs)
        {
            error = $"{args[0]} takes {verb.Inputs} argument(s) besides its options, not {inputs.Count}";
            return null;
        }

        var arguments = new ProofLiveArguments(verb.Verb, args[0], inputs, values);
        return arguments.Read(values, out error) ? arguments : null;
    }

    #endregion

    #region Tools

    /// <summary>Reads what the verb's arguments and options are made of: the job's id, the options of a run or a replay.</summary>
    private bool Read(IReadOnlyDictionary<string, string> values, out string? error)
    {
        error = null;
        if (Verb == ProofLiveVerb.Fetch)
        {
            if (!Guid.TryParse(Inputs[0], out var id))
            {
                error = $"'{Shown(Inputs[0])}' is not a job id (run and replay print it: \"ProofRun submitted: job <id>\")";
                return false;
            }

            Job = id;
        }

        if (Verb is ProofLiveVerb.Preflight or ProofLiveVerb.Run)
        {
            var check = ProofLiveArgumentsOptions.Check(values, out error);
            if (check == null)
                return false;

            CheckOptions = check;
        }

        if (Verb is ProofLiveVerb.ReplayPreflight or ProofLiveVerb.Replay)
        {
            var replay = ProofLiveArgumentsOptions.Replay(values, out error);
            if (replay == null)
                return false;

            ReplayOptions = replay;
        }

        return true;
    }

    /// <summary>What of an argument a refusal repeats: at most 64 characters.</summary>
    private static string Shown(string argument)
    {
        return argument.Length <= 64 ? argument : argument[..64];
    }

    #endregion

    #region Properties

    /// <summary>What the tool is asked to do.</summary>
    public ProofLiveVerb Verb { get; }

    /// <summary>The verb as it was written.</summary>
    public string Word { get; }

    /// <summary>The positional arguments: the item set; the manifest, the challenge and the project; the job's id; the folder and the kit's expectations.</summary>
    public IReadOnlyList<string> Inputs { get; }

    /// <summary>The value of <c>--out</c>; null when it was not given.</summary>
    public string? Output { get; }

    /// <summary>The profile <c>prepare</c> prepares (<c>--profile</c>); empty for the controller's own.</summary>
    public string Profile { get; }

    /// <summary>The options of a check run as given: a number that was not given is 0 (the default), the rates aside, which are the defaults of a new instance.</summary>
    public ProofCheckOptionsData CheckOptions { get; private set; } = new();

    /// <summary>The options of a replay as given.</summary>
    public ProofReplayOptionsData ReplayOptions { get; private set; } = new();

    /// <summary>The job <c>fetch</c> fetches; null for every other verb.</summary>
    public Guid? Job { get; private set; }

    #endregion
}
