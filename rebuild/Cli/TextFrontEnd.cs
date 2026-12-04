using System.Text.Json;
using Survival.Web;

namespace Survival.Cli;

/// The game as text, over the page's own boundary: it talks to GameHost only through NewGame, Act,
/// View, Save and Load, and reads only the views. It starts verbs by their view id and runs a job
/// out in chunks of ChunkMinutes, the body's own sleep included, as the page does. dev adds the
/// commands that read the world itself (Dev).
sealed class TextFrontEnd
{
    /// The game minutes each advance asks for. Held work is one session however it is cut, so the
    /// chunk changes how often lines print, never what happens.
    public const int ChunkMinutes = 60;
    public const string DefaultSavePath = "rebuild-save.json";

    const string Commands = "try COMMAND, verbs, do N|LABEL [K] [MINUTES], do Move X Y, wait N, sleep N, status, inv, body, map, save [file], load [file], quit";

    readonly GameHost _host;
    readonly TextWriter _out;
    readonly Dev? _dev;
    ViewDto _view = null!;
    IReadOnlyList<LogDto> _shownLog = [];
    readonly List<string> _journal = [];

    /// What the last command did beyond the view, for PlaytestLog: the journal lines it printed, why it
    /// skipped when it was a `try` of what is not on offer, the file it loaded or saved.
    public IReadOnlyList<string> Journal => _journal;
    public string? Skipped { get; private set; }
    public string? SaveFile { get; private set; }

    /// The one whose verb ids the next command posts.
    public ViewDto View => _view;

    public TextFrontEnd(GameHost host, TextWriter output, bool dev)
    {
        (_host, _out) = (host, output);
        if (dev) _dev = new Dev(host, output);
    }

    public void Start(int seed)
    {
        string view = _host.NewGame(seed);
        _dev?.Watch();
        Show(view);
        Status();
    }

    string Help => $"Commands: {Commands}{(_dev != null ? $", {Dev.Commands}" : "")}";

    /// Runs one command line. False once the session is over: quit, or the run has ended. A command
    /// the CLI does not know, or a verb the view does not offer, throws ArgumentException.
    public bool Run(string line)
    {
        _journal.Clear();
        Skipped = SaveFile = null;
        return RunLine(line);
    }

    bool RunLine(string line)
    {
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return true;
        switch (parts[0])
        {
            case "quit": return false;
            case "try": return Try(string.Join(' ', parts[1..]));
            case "help":
                _out.WriteLine(Help);
                _out.WriteLine(CommandLine.Options);
                return true;
            case "verbs": Print(ViewText.Verbs(_view, VerbChoice.Numbered(_view))); return true;
            case "inv": Print(ViewText.Pack(_view.Pack)); return true;
            case "body": Print(ViewText.Body(_view)); return true;
            case "map": Print(ViewText.Map(_view)); return true;
            case "status": Show(_host.View()); break;
            case "do": Do(parts[1..]); break;
            case "wait": Wait(Minutes(parts)); break;
            case "sleep": Sleep(Minutes(parts)); break;
            case "save":
                SaveFile = SavePath(parts);
                File.WriteAllBytes(SavePath(parts), _host.Save());
                _out.WriteLine($"Saved to {SavePath(parts)}");
                return true;
            case "load":
                _shownLog = [];
                SaveFile = SavePath(parts);
                string loaded = _host.Load(File.ReadAllBytes(SavePath(parts)));
                _dev?.Watch();
                Show(loaded);
                _out.WriteLine($"Loaded {SavePath(parts)}");
                break;
            default:
                if (_dev == null || !_dev.Run(parts, out string? view))
                    throw new ArgumentException($"No command '{parts[0]}'. {Help}");
                if (view == null) return true;
                Show(view);
                break;
        }
        Status();
        if (ViewText.Ending(_view) is { } ending)
        {
            _out.WriteLine(ending);
            return false;
        }
        return true;
    }

    /// `try COMMAND`: the command, or, when it names a verb or command not on offer, a note and on: a
    /// script that eats or drinks what one seed has and another lacks goes on past it.
    bool Try(string line)
    {
        try
        {
            return RunLine(line);
        }
        catch (ArgumentException e)
        {
            Skipped = e.Message;
            _out.WriteLine($"  (skipped: {e.Message})");
            return true;
        }
    }

    /// `do N|LABEL [K] [MINUTES]`: a verb by its number in the latest listing or by its label, then the
    /// numbers it takes: its Kth way where it offers ways, how long where it offers durations; a fight's
    /// Move takes the cell, X Y.
    void Do(string[] words)
    {
        if (words.Length == 0) throw new ArgumentException("do needs a verb: its number from `verbs`, or its label");
        var numbered = VerbChoice.Numbered(_view);
        int argsFrom = words.Length;
        while (argsFrom > 1 && int.TryParse(words[argsFrom - 1], out _)) argsFrom--;
        VerbDto verb = argsFrom == 1 && int.TryParse(words[0], out int n)
            ? VerbChoice.ByNumber(numbered, n)
            : VerbChoice.Resolve(numbered, string.Join(' ', words[..argsFrom]), _view.Combat != null);
        var numbers = words[argsFrom..].Select(int.Parse).ToList();

        if (verb.Kind == "fight-move")
        {
            if (numbers.Count != 2) throw new ArgumentException($"'{verb.Label}' takes the cell to move to: do {verb.Label} X Y");
            RunJob(new ActDto(verb.Id, To: new CellDto(numbers[0], numbers[1])), verb);
            return;
        }
        int? choice = null, minutes = null;
        var queue = new Queue<int>(numbers);
        if (verb.Variants != null && queue.TryDequeue(out int k))
            choice = k >= 1 && k <= verb.Variants.Count ? k - 1 : throw new ArgumentException($"'{verb.Label}' has ways 1 to {verb.Variants.Count}, not {k}");
        if (verb.Durations != null && queue.TryDequeue(out int m)) minutes = m;
        if (queue.Count > 0) throw new ArgumentException($"Too many numbers for '{verb.Label}': it takes {(verb.Variants != null ? "a way, " : "")}{(verb.Durations != null ? "minutes, " : "")}nothing more");
        Print(ViewText.JobEnd(RunJob(new ActDto(verb.Id, Minutes: minutes, Choice: choice), verb)));
    }

    /// Waits by the Wait verb, again and again until the minutes asked for have passed: it offers
    /// no durations of its own. Stops at the first wait that ends any other way (a predator in sight, the body's sleep).
    void Wait(int minutes)
    {
        int waited = 0;
        JobDto? last = null;
        while (waited < minutes)
        {
            var verb = VerbChoice.Resolve(VerbChoice.Numbered(_view), "Wait", _view.Combat != null);
            last = RunJob(new ActDto(verb.Id), verb);
            waited += Math.Max(1, last.DoneMinutes);
            if (last.Outcome != "finished" || last.Label != verb.Label || ViewText.Ending(_view) != null) break;
        }
        if (last!.Outcome == "finished" && last.Reason == null) _out.WriteLine($"  {last.Label}: finished after {waited} min");
        else Print(ViewText.JobEnd(last));
    }

    /// Sleeps by the Sleep verb, for the offered duration nearest the minutes asked for.
    void Sleep(int minutes)
    {
        var verb = VerbChoice.Resolve(VerbChoice.Numbered(_view), "Sleep", _view.Combat != null);
        int? duration = verb.Durations is { Count: > 0 } d ? VerbChoice.Nearest(d, minutes) : null;
        Print(ViewText.JobEnd(RunJob(new ActDto(verb.Id, Minutes: duration), verb)));
    }

    /// Starts a verb and advances it in chunks until no job is under way: the job, and the body's sleep
    /// if it takes over. Returns the last job.
    JobDto RunJob(ActDto start, VerbDto verb)
    {
        if (verb.Odds != null) _out.WriteLine(ViewText.Odds("odds", verb.Odds));
        if (verb.Trip?.Risk is { } risk) _out.WriteLine(ViewText.Odds("injury risk", risk));
        Show(_host.Act(Json(start)));
        string label = _view.Job!.Label;
        while (_view.Job is { Finished: false } job)
        {
            if (job.Label != label) _out.WriteLine($"  {label = job.Label}: your body takes over");
            Show(_host.Act(Json(new ActDto(Advance: ChunkMinutes))));
        }
        return _view.Job!;
    }

    static string Json(ActDto act) => JsonSerializer.Serialize(act, HostJson.Default.ActDto);

    /// Takes in a view from the host: prints the log lines it brings and the receipt, once each.
    void Show(string json)
    {
        _view = JsonSerializer.Deserialize(json, HostJson.Default.ViewDto) ?? throw new JsonException("The host gave no view");
        var log = _view.Log;
        int seen = Overlap(_shownLog, log);
        if (seen == 0 && _shownLog.Count > 0 && log.Count > 0) _out.WriteLine("  (earlier lines not shown)");
        foreach (var line in log.Skip(seen)) PrintJournal(ViewText.Log(_view, line));
        _shownLog = log;
        if (_view.Receipt is { } receipt)
            foreach (var line in ViewText.Receipt(_view, receipt)) PrintJournal(line);
        _dev?.PrintUnheard(_view);
    }

    /// How many lines the new log shares with the end of the last one shown: the view carries the log's
    /// latest lines only, so what was printed is the longest tail of the old that heads the new.
    static int Overlap(IReadOnlyList<LogDto> shown, IReadOnlyList<LogDto> log)
    {
        for (int k = Math.Min(shown.Count, log.Count); k > 0; k--)
            if (shown.Skip(shown.Count - k).SequenceEqual(log.Take(k))) return k;
        return 0;
    }

    void PrintJournal(string line)
    {
        _out.WriteLine(line);
        _journal.Add(line.Trim());
    }

    void Status()
    {
        if (_view.Combat is { } fight) Print(ViewText.Fight(fight));
        Print(ViewText.Status(_view));
    }

    void Print(IEnumerable<string> lines)
    {
        foreach (var line in lines) _out.WriteLine(line);
    }

    public static int Minutes(string[] parts) =>
        parts.Length == 2 && int.TryParse(parts[1], out int m) && m > 0 ? m : throw new ArgumentException($"{parts[0]} takes minutes: {parts[0]} N");

    static string SavePath(string[] parts) => parts.Length > 1 ? parts[1] : DefaultSavePath;
}
