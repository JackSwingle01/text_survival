using System.Text.Json;
using Survival.Web;

namespace Survival.Cli;

/// The game as text, over the page's own boundary: it talks to GameHost only through NewGame, Act,
/// View, Save and Load, and reads only the views. It starts verbs by their view id and runs each
/// out in chunks of ChunkMinutes, the body's own sleep included, as the page does. It shows what the
/// page shows and no more, in the form an agent playing from a script needs: where the page's player
/// watches the clock run and presses Stop, an activity here stops at news (News). dev adds the
/// commands that read the world itself (Dev).
sealed class TextFrontEnd
{
    /// The game minutes each advance asks for: how soon after bad news an activity stops. Held work is one
    /// session however it is cut, so the chunk changes nothing else.
    public const int ChunkMinutes = 10;
    public const string DefaultSavePath = "rebuild-save.json";

    public const string Commands = """
        Commands, one to an argument (or a line of stdin):
          status               time, weather, needs, place, fire, alerts, and where each walk goes
          verbs [HEADING]      the verbs on offer, numbered, under their headings (walk, here, pack, make, a feature's name);
                               HEADING lists one heading, `verbs make` every recipe with what it takes
          do N|LABEL [K] [MIN] runs a verb, by its number in the last `verbs` list or by its label; words of a label, in its
                               order, will do where they name one verb ("do take sticks"). K: its Kth way, where it lists
                               ways; MIN: how long, where it offers durations (the nearest offered)
          do Move X Y          in a fight, moves to cell X Y
          wait N               waits N minutes
          sleep N              sleeps for the offered duration nearest N minutes
          look [X Y]           everything you know of a tile you have seen: here, without X Y
          map [R]              the map you know, its legend, cliffs and ravines, and what you remember on it;
                               R: only R tiles round you, with coordinates
          inv                  the pack, gear and clothes
          body                 core temperature, stores, what the air feels like and why, effects, injuries, skills
          stops on|off         whether an activity stops at news: a new alert (shivering, bleeding, a predator near...) or
                               the fire here going out; on at the start, as the page's player would press Stop
          try COMMAND          COMMAND, but where it names a verb or command not on offer, a note instead of an
                               error that ends the session
          save [FILE]          saves, to rebuild-save.json without FILE
          load [FILE]
          quit
        """;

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
    /// What `verbs` last listed: what a number in `do N` names.
    List<NumberedVerb>? _listed;
    bool _stops = true;

    /// The one whose verb ids the next command posts.
    public ViewDto View => _view;

    public TextFrontEnd(GameHost host, TextWriter output, bool dev)
    {
        (_host, _out) = (host, output);
        if (dev) _dev = new Dev(host, output);
    }

    public void Start(int seed) => Start(new NewGameDto(seed), TextWriter.Null);

    /// The hours of the pass each slice lives before saying how far it has got.
    const int SettleSliceMinutes = 6 * 60;

    /// A new world as the page's new-game screen makes it. With a settling pass first (--settle), progress gets a line a
    /// slice and what became of the band; the output gets what a plain start gives it, from the day the player arrives.
    public void Start(NewGameDto game, TextWriter progress)
    {
        string view = _host.NewGame(game);
        if (game.Settle)
        {
            Settle(progress);
            return;
        }
        _dev?.Watch();
        Show(view);
        Status();
    }

    /// Runs the host's pass under way to its end, then starts as a plain start does.
    internal void Settle(TextWriter progress)
    {
        SettlingDto at;
        do
        {
            at = Settling(_host.Settle(SettleSliceMinutes));
            progress.WriteLine($"settling: day {at.Day} of {at.Days}, {at.DonePct:0%}");
        } while (!at.Done);
        progress.WriteLine($"settled: {at.Crossed} crossed, {at.Dead} died, {at.InValley} live on in the valley");
        string view = _host.View();
        _dev?.Watch();
        Show(view);
        Status();
    }

    static SettlingDto Settling(string json) => JsonSerializer.Deserialize(json, HostJson.Default.SettlingDto) ?? throw new JsonException("The host gave no progress");

    /// Starts from a save instead of a new world.
    public void Start(string savePath)
    {
        Load(savePath);
        Status();
    }

    /// Saves, stopping the activity under way first: for the end of a session however it ended.
    public void SaveOnExit(string path)
    {
        if (_view.Underway is { Finished: false }) Show(_host.Act(Json(new ActDto(Stop: true))));
        Save(path);
    }

    string Help => $"{Commands}\n{(_dev != null ? $"Dev commands: {Dev.Commands}" : "")}";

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
            case "verbs":
                _listed = VerbChoice.Numbered(_view);
                Print(ViewText.Verbs(_view, _listed, parts.Length > 1 ? string.Join(' ', parts[1..]) : null));
                return true;
            case "inv": Print(ViewText.Pack(_view.Pack)); return true;
            case "body": Print(ViewText.Body(_view)); return true;
            case "map": Print(ViewText.Map(_view, parts.Length > 1 ? Number(parts, 1) : null)); return true;
            case "look": Look(parts); return true;
            case "stops":
                _stops = parts.Length == 2 && parts[1] is "on" or "off" ? parts[1] == "on" : throw new ArgumentException("stops takes on or off");
                return true;
            case "status": Show(_host.View()); break;
            case "do": Do(parts[1..]); break;
            case "wait": Wait(Minutes(parts)); break;
            case "sleep": Sleep(Minutes(parts)); break;
            case "save":
                Save(SavePath(parts));
                return true;
            case "load":
                Load(SavePath(parts));
                break;
            default:
                if (_dev == null || !_dev.Run(parts, out string? view))
                    throw new ArgumentException($"No command '{parts[0]}': `help` lists them");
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

    void Save(string path)
    {
        SaveFile = path;
        File.WriteAllBytes(path, _host.Save());
        _out.WriteLine($"Saved to {path}");
    }

    void Load(string path)
    {
        SaveFile = path;
        _shownLog = [];
        _listed = null;
        string loaded = _host.Load(File.ReadAllBytes(path));
        _dev?.Watch();
        Show(loaded);
        _out.WriteLine($"Loaded {path}");
    }

    /// `look [X Y]`: the menu the page opens on a tile clicked, here without X Y.
    void Look(string[] parts)
    {
        var (x, y) = parts.Length == 1 ? (_view.Place.X, _view.Place.Y)
            : parts.Length == 3 ? (Number(parts, 1), Number(parts, 2)) : throw new ArgumentException("look takes a tile, look X Y, or nothing for here");
        if (x < 0 || y < 0 || x >= _view.Map.Width || y >= _view.Map.Height)
            throw new ArgumentException($"{x},{y} is off the map: x 0 to {_view.Map.Width - 1}, y 0 to {_view.Map.Height - 1}");
        Show(_host.Act(Json(new ActDto(Look: new CellDto(x, y)))));
        if (_view.Look is { Sheet: not null } menu) Print(ViewText.Menu(_view, menu));
        else _out.WriteLine($"  {x},{y}: never seen");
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
        var numbers = words[argsFrom..].Select(int.Parse).ToList();
        VerbDto verb = argsFrom == 1 && int.TryParse(words[0], out int n)
            ? VerbChoice.ByNumber(numbered, _listed, n, numbers.FirstOrDefault())
            : VerbChoice.Resolve(numbered, string.Join(' ', words[..argsFrom]), _view.Combat != null);

        if (verb.Kind == "fight-move")
        {
            if (numbers.Count != 2) throw new ArgumentException($"'{verb.Label}' takes the cell to move to: do {verb.Label} X Y");
            RunVerb(new ActDto(verb.Id, To: new CellDto(numbers[0], numbers[1])), verb);
            return;
        }
        int? choice = null, minutes = null;
        var queue = new Queue<int>(numbers);
        if (verb.Variants != null && queue.TryDequeue(out int k))
            choice = k >= 1 && k <= verb.Variants.Count ? k - 1 : throw new ArgumentException($"'{verb.Label}' has ways 1 to {verb.Variants.Count}, not {k}");
        if (verb.Durations != null && queue.TryDequeue(out int m))
        {
            minutes = VerbChoice.Nearest(verb.Durations, m);
            if (minutes != m) _out.WriteLine($"  ({verb.Label} runs {string.Join("/", verb.Durations)} min: {minutes}, the nearest)");
        }
        if (queue.Count > 0) throw new ArgumentException($"Too many numbers for '{verb.Label}': it takes {(verb.Variants != null ? "a way, " : "")}{(verb.Durations != null ? "minutes, " : "")}nothing more");
        Print(ViewText.Ended(RunVerb(new ActDto(verb.Id, Minutes: minutes, Choice: choice), verb)));
    }

    /// Waits by the Wait verb, again and again until the minutes asked for have passed: it offers
    /// no durations of its own. Stops at the first wait that ends any other way (a predator in sight, the
    /// body's sleep, bad news).
    void Wait(int minutes)
    {
        int waited = 0;
        UnderwayDto? last = null;
        var watch = Watching();
        while (waited < minutes)
        {
            var verb = VerbChoice.Resolve(VerbChoice.Numbered(_view), "Wait", _view.Combat != null);
            last = RunVerb(new ActDto(verb.Id), verb, watch);
            waited += Math.Max(1, last.DoneMinutes);
            if (last.Outcome != "finished" || last.Label != verb.Label || ViewText.Ending(_view) != null) break;
            if (_stops && waited < minutes && News(watch) is { } news)
            {
                _out.WriteLine($"  (stopping {verb.Label}: {news})");
                break;
            }
        }
        if (last!.Outcome == "finished" && last.Reason == null) _out.WriteLine($"  {last.Label}: finished after {waited} min");
        else Print(ViewText.Ended(last));
    }

    /// Sleeps by the Sleep verb, for the offered duration nearest the minutes asked for.
    void Sleep(int minutes)
    {
        var verb = VerbChoice.Resolve(VerbChoice.Numbered(_view), "Sleep", _view.Combat != null);
        int? duration = verb.Durations is { Count: > 0 } d ? VerbChoice.Nearest(d, minutes) : null;
        Print(ViewText.Ended(RunVerb(new ActDto(verb.Id, Minutes: duration), verb)));
    }

    /// Starts a verb and advances it in chunks until nothing is under way: the verb, and the body's sleep
    /// if it takes over. With stops on, the verb chosen stops at the first news. Returns the last under way.
    UnderwayDto RunVerb(ActDto start, VerbDto verb, Watch? watch = null)
    {
        if (verb.Odds != null) _out.WriteLine(ViewText.Odds("odds", verb.Odds));
        if (verb.Trip?.Risk is { } risk) _out.WriteLine(ViewText.Odds("injury risk", risk));
        watch ??= Watching();
        Show(_host.Act(Json(start)));
        string chosen = _view.Underway!.Label, label = chosen;
        bool stopped = false;
        while (_view.Underway is { Finished: false } underway)
        {
            if (underway.Label != label) _out.WriteLine($"  {label = underway.Label}: your body takes over");
            if (_stops && !stopped && underway.Label == chosen && News(watch) is { } news)
            {
                stopped = true;
                _out.WriteLine($"  (stopping {chosen}: {news})");
                Show(_host.Act(Json(new ActDto(Stop: true))));
                continue;
            }
            Show(_host.Act(Json(new ActDto(Advance: ChunkMinutes))));
        }
        return _view.Underway!;
    }

    /// The view as a verb starts, for News: its alerts, and whether the fire here burns.
    sealed record Watch(HashSet<string> Alerted, bool Burning);

    Watch Watching() => new([.. _view.Alerts.Select(a => a.Id)], _view.Fire?.Burning == true);

    /// What a player watching the page would stop for since the watch began: a new alert, or the fire here going out.
    string? News(Watch since) =>
        _view.Alerts.FirstOrDefault(a => !since.Alerted.Contains(a.Id)) is { } alert ? ViewText.Alert(alert)
        : since.Burning && _view.Fire?.Burning != true ? $"the fire is {(_view.Fire?.Phase ?? "out").ToLowerInvariant()}" : null;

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

    static int Number(string[] parts, int i) =>
        int.TryParse(parts[i], out int n) ? n : throw new ArgumentException($"{parts[0]} takes whole numbers, not '{parts[i]}'");

    public static int Minutes(string[] parts) =>
        parts.Length == 2 && int.TryParse(parts[1], out int m) && m > 0 ? m : throw new ArgumentException($"{parts[0]} takes minutes: {parts[0]} N");

    static string SavePath(string[] parts) => parts.Length > 1 ? parts[1] : DefaultSavePath;
}
