using System.Text;
using System.Text.Json;

namespace Survival.Web;

/// The whole boundary between a UI and the game: NewGame, Act, View, Save, Load. JSON in, JSON views
/// out, bytes for saves; no Sim type crosses it, so the same calls can sit behind JSExport in a Web
/// Worker (rebuild/Web/App) or behind HTTP on a server.
///
/// The action vocabulary is the game's own: every view lists verbs (Verbs.At, and Combat's round
/// actions in a fight) under ids, and the client posts an id back. The host keeps the exact activity
/// behind each id, for that view only: an id from an older view is refused, never guessed at.
///
/// Time is paced by the client. Posting a verb sets it under way; posting {"advance":N} runs it for up to N
/// more game minutes, so a long action comes back as many views and the clock is seen to move. Waiting,
/// resting, sleeping, walking and making run in those chunks, because Sim continues each of them
/// across steps (a crossing resumes; a project in the pack is picked up where it was left). Work (foraging,
/// butchering, cooking) runs in those chunks too, held between them (Sim.Step with more), so it is one
/// session however it is cut, and a stop ends it at the minute it was pressed (Sim.Finish).
public sealed class GameHost
{
    World? _world;
    SettlingPass? _settling;
    Underway? _underway;
    int _gen;
    readonly Dictionary<string, Func<CellDto?, int?, int?, Underway>> _verbs = [];
    readonly List<LogDto> _log = [];
    // What the rounds of the fight under way told: the fight screen's own lines, apart from the walk before it.
    readonly List<LogDto> _encounterLog = [];
    ReceiptDto? _receipt;
    // Sim looks around on the first minute awake, which falls in whatever the player does next, so
    // the minute sleep ended is what tells that look's news is the morning's.
    long? _sleptUntil;
    // The tile whose menu each view carries (ActDto.Look).
    TileId? _look;

    public const int MaxLog = 80;

    World W => _world ?? throw new InvalidOperationException("No game: call NewGame or Load first");

    /// Read access for tests and dev scenarios; the page never sees it.
    internal World World => W;

    public string NewGame(int seed) => NewGame(new NewGameDto(seed));

    /// A NewGameDto as the page posts it.
    public string NewGame(string json) =>
        NewGame(JsonSerializer.Deserialize(json, HostJson.Default.NewGameDto) ?? throw new JsonException("No new game"));

    /// The one way a game begins. Returns its first view; with Settle, the settling pass's progress instead: Settle runs it
    /// on, and the slice that ends it begins the game. The pass is off unless a front end asks, since it takes minutes.
    public string NewGame(NewGameDto game)
    {
        var start = new GameStart(game.Seed, game.Camp, SeasonNamed(game.Season)
            ?? throw new ArgumentException($"No season '{game.Season}': one of {string.Join(", ", Enum.GetNames<Season>())}", nameof(game)));
        if (game.Settle) return BeginSettling(SettlingPass.Begin(start, game.Days, game.People));
        _settling = null;
        Begin(World.Start(start)); // it has already looked around once: the map opens on what is in view
        return View();
    }

    /// A season by its name, in any case; null for a name that is none.
    public static Season? SeasonNamed(string name) =>
        Enum.GetValues<Season>().Where(s => string.Equals(s.ToString(), name, StringComparison.OrdinalIgnoreCase)).Cast<Season?>().FirstOrDefault();

    void Begin(World world)
    {
        _world = world;
        Reset();
        var with = world.Agents.Values.Where(a => !a.Mind.FromInput && Fauna.HasHands(a) && Company.IsCompany(a, world.Agent(AgentId.Player))).Select(a => Names.Person(world, a.Id)).ToList();
        _log.Add(new LogDto(world.Minute, with.Count == 0 ? "Separated from the tribe in the crossing. You are alone at the camp."
            : $"Separated from the tribe in the crossing. {Names.And(with)} made it to the camp with you.", "plain", "shelter")); _log.Add(new LogDto(world.Minute, "Your goal is to cross the dangerous mountain pass in the east.", "plain", "shelter"));
    }

    internal string BeginSettling(SettlingPass pass)
    {
        (_world, _settling) = (null, pass);
        return Progress(pass);
    }

    /// Lives up to this many more minutes of the pass and says how far it has got. The slice that ends it begins the
    /// player's game: View answers from then on.
    public string Settle(int minutes)
    {
        var pass = _settling ?? throw new InvalidOperationException("No settling pass under way: call NewGame with Settle first");
        pass.Advance(minutes);
        return Conclude(pass);
    }

    /// Ends the pass under way at the minute it has reached and begins the player's game there.
    public string StopSettling()
    {
        var pass = _settling ?? throw new InvalidOperationException("No settling pass under way: call NewGame with Settle first");
        pass.Stop();
        return Conclude(pass);
    }

    string Conclude(SettlingPass pass)
    {
        if (pass.Done)
        {
            _settling = null;
            Begin(pass.Finish());
            _log.Add(new LogDto(W.Minute, $"The tribe left this camp {(pass.DaysLong == 1 ? "a day" : $"{pass.DaysLong} days")} ago, for the pass.", "plain", "shelter"));
        }
        return Progress(pass);
    }

    static string Progress(SettlingPass pass) => JsonSerializer.Serialize(new SettlingDto(pass.DonePct, pass.Day, pass.DaysLong, pass.Done,
        pass.Crossed, pass.Dead, pass.InValley, pass.ElapsedMinutes), HostJson.Default.SettlingDto);

    /// One post from the client: {"verb":"12.3"} starts that verb; {"advance":15} runs the activity under way
    /// for up to 15 game minutes; {"stop":true} drops it; {"wait":1}, with nothing under way, waits that many minutes
    /// at once, leaving nothing under way: the page's idle clock. Returns the view after.
    public string Act(string json)
    {
        var a = JsonSerializer.Deserialize(json, HostJson.Default.ActDto) ?? throw new JsonException("No action");
        if (a.Verb != null)
        {
            if (_underway is { Finished: false }) throw new InvalidOperationException($"An activity is under way ({_underway.Label}): advance or stop it first");
            if (!_verbs.TryGetValue(a.Verb, out var start))
                throw new ArgumentException($"No verb '{a.Verb}' in the current view (generation {_gen})");
            _underway = start(a.To, a.Minutes, a.Choice);
        }
        else if (a.Advance is int minutes)
        {
            if (_underway is not { Finished: false } underway) throw new InvalidOperationException("Nothing under way to advance");
            if (minutes <= 0) throw new ArgumentOutOfRangeException(nameof(json), minutes, "Advance needs at least one minute");
            Run(underway, minutes);
        }
        else if (a.Wait is int waited)
        {
            if (_underway is { Finished: false }) throw new InvalidOperationException($"An activity is under way ({_underway.Label}): advance or stop it first");
            if (waited <= 0) throw new ArgumentOutOfRangeException(nameof(json), waited, "A wait needs at least one minute");
            var wait = Survival.Verbs.At(W, AgentId.Player).Tile.Single(v => v.Activity is Wait);
            _underway = UnderwayFor(wait with { Minutes = waited }, null, null);
            if (!_underway.Finished) Run(_underway, waited);
        }
        else if (a.Look is { } look)
        {
            var at = new TileId(look.X, look.Y);
            if (!Map.Of(W).InBounds(at)) throw new ArgumentOutOfRangeException(nameof(json), at, "Look at a tile on the map");
            _look = at;
        }
        else if (a.Stop == true)
        {
            if (_underway is { Finished: false } underway)
            {
                if (underway.Held) Took(underway, new StepResult(Sim.Finish(W, AgentId.Player), 0, StepOutcome.Finished, null));
                underway.Finish("stopped", null);
            }
        }
        else throw new ArgumentException("An act names a verb, an advance, a wait, a stop or a look");
        if (_underway is { Finished: true, SleptLightly: { } slept } over)
        {
            foreach (var line in Narration.Heard(W, [slept])) _log.Add(Words.Log(line));
            over.SleptLightly = null;
        }
        if (_underway is not { Finished: false } && BodyTakesOver() is { } asleep) _underway = asleep;
        return View();
    }

    public string View() => JsonSerializer.Serialize(BuildView(), HostJson.Default.ViewDto);

    public byte[] Save()
    {
        if (_underway is { Finished: false }) throw new InvalidOperationException("Finish or stop the activity under way before saving");
        return Encoding.UTF8.GetBytes(Survival.Save.ToJson(W));
    }

    public string Load(byte[] bytes)
    {
        _world = Survival.Save.FromJson(Encoding.UTF8.GetString(bytes));
        Reset();
        _log.Add(new LogDto(_world.Minute, "Loaded.", "plain", "ui/storage"));
        return View();
    }

    void Reset()
    {
        _underway = null;
        _receipt = null;
        _sleptUntil = null;
        _look = null;
        _log.Clear();
        _encounterLog.Clear();
        _verbs.Clear();
    }

    // ---- the activity under way ----

    /// A verb under way. Budget: the minutes it runs for, or null for work that stops itself.
    internal sealed class Underway(string label, string kind, Activity activity, int? budget, bool chunked, TileId from, Direction? dir)
    {
        public string Label { get; } = label;
        public string Kind { get; } = kind;
        public Activity Activity { get; } = activity;
        public int? Budget { get; } = budget;
        /// Whether Sim continues it across steps, so it can be run in the client's chunks.
        public bool Chunked { get; } = chunked;
        public TileId From { get; } = from;
        public Direction? Dir { get; } = dir;
        public int Done { get; set; }
        /// Work held in Sim between its chunks (Sim.Step with more): a stop must finish it.
        public bool Held { get; set; }
        /// Its work session, ended or held: what the forage screen draws its finds from.
        public WorkSession? Session { get; set; }
        public bool Finished { get; private set; }
        /// How it ended (Sim's StepOutcome, or stopped by the client), once it has.
        public string? Outcome { get; private set; }
        public string? Reason { get; private set; }
        /// Told once, as the whole sleep ends: Sim ends a sleep with each of the client's chunks.
        public SleptLightly? SleptLightly { get; set; }
        /// How the fight ended, when a step of it ended one: said in place of Sim's bare "fight over".
        public string? EncounterEnding { get; set; }
        public void Finish(string outcome, string? reason)
        {
            if (Finished) return;
            (Finished, Outcome, Reason) = (true, outcome, reason);
        }
        public void Finish(StepResult r) => Finish(r.Outcome.ToString().ToLowerInvariant(), EncounterEnding ?? r.Reason);
    }

    /// minutes: how long to run it, one of the verb's durations, where it offers a choice. choice: which of its
    /// variants (Verb.Variants), by index; the verb's own activity when none.
    Underway UnderwayFor(Verb v, int? minutes, int? choice)
    {
        if (choice is int c)
        {
            if (v.Variants is not { } ways || c < 0 || c >= ways.Count) throw new ArgumentException($"'{v.Label}' has no choice {c}");
            v = v with { Activity = ways[c].Activity, Refused = ways[c].Refused, Label = $"{v.Label} ({ways[c].Label})" };
        }
        var p = W.Agent(AgentId.Player);
        bool chunked = Activities.Of(v.Activity).Chunking != Chunking.Whole;
        if (minutes is int m && v.Durations?.Contains(m) != true)
            throw new ArgumentException($"'{v.Label}' does not run for {m} minutes");
        int? budget = minutes ?? (v.Minutes == Verbs.UntilDoneMinutes ? null : v.Minutes);
        var underway = new Underway(v.Label, ViewBuilder.KindOf(v.Activity), v.Activity, budget, chunked, p.Tile, (v.Activity as Travel)?.Dir);
        // A refused verb never starts: no time passes, and the refusal comes back as its reason.
        if (v.Refused != null) underway.Finish("refused", v.Refused.Reason);
        return underway;
    }

    /// Dropped asleep from exhaustion (Body.IsAsleep), the player has nothing to choose until they wake:
    /// the activity under way is the body's own sleep, run in the client's chunks like any other, and no stop
    /// ends it (a stop ends it, and the next is the sleep again). Only while that sleep can run: a
    /// fight holds a sleeper to its rounds, and its view offers them.
    Underway? BodyTakesOver()
    {
        var p = W.Agent(AgentId.Player);
        if (!Sim.IsAlive(p) || !Body.IsAsleep(p.Body)) return null;
        var sleep = new Sleep(AgentId.Player);
        if (Sim.Refusal(W, sleep) != null) return null;
        return new Underway("Asleep", ViewBuilder.KindOf(sleep), sleep, Body.AsleepMinutesLeft(p.Body), chunked: true, p.Tile, null);
    }

    /// Work that takes time, run in chunks and held between them: a search, a butchering, a walk about.
    static bool HeldWork(Activity a) => Activities.Of(a).Chunking == Chunking.HeldInChunks;

    void Run(Underway underway, int chunk)
    {
        var w = W;
        if (!underway.Chunked)
        {
            var whole = Sim.Step(w, underway.Activity, underway.Budget ?? Verbs.UntilDoneMinutes);
            Took(underway, whole);
            underway.Finish(whole);
            return;
        }
        int left = (underway.Budget ?? Verbs.UntilDoneMinutes) - underway.Done;
        int minutes = Math.Min(chunk, left);
        bool more = HeldWork(underway.Activity) && minutes < left;
        var r = Sim.Step(w, underway.Activity, minutes, more);
        underway.Session = r.Work ?? underway.Session;
        underway.Held = more && Sim.WorkUnderWay(w, AgentId.Player) != null;
        Took(underway, r);
        // A chunk that ran all its minutes with no reason has only reached the client's chunk boundary;
        // anything else (a stop with a reason: arrived, made, interrupted, refused) is its end.
        if (r.Reason != null || r.MinutesElapsed < minutes || underway.Done >= (underway.Budget ?? Verbs.UntilDoneMinutes)) underway.Finish(r);
    }

    void Took(Underway underway, StepResult r)
    {
        underway.Done += r.MinutesElapsed;
        foreach (var n in r.Events.OfType<Noticed>().Where(n => n.Who == AgentId.Player && Woke(underway, n)))
            _receipt = Morning(n.Receipt);
        underway.SleptLightly = r.Events.OfType<SleptLightly>().LastOrDefault(e => e.Who == AgentId.Player) ?? underway.SleptLightly;
        foreach (var line in Narration.Heard(W, r.Events).Where(l => l.Event is not SleptLightly))
        {
            _log.Add(Words.Log(line));
            if (underway.Activity is Fight) _encounterLog.Add(Words.Log(line));
            if (line.Event is EncounterEnded) underway.EncounterEnding = line.Text;
        }
        if (_log.Count > MaxLog) _log.RemoveRange(0, _log.Count - MaxLog);
        if (underway.Activity is Sleep) _sleptUntil = W.Minute;
    }

    /// Only waking tells what changed: coming back from a trip, the page shows the camp as it is.
    bool Woke(Underway underway, Noticed n) => underway.Activity is Sleep || n.Minute <= _sleptUntil + 1;

    ReceiptDto Morning(Receipt r)
    {
        var lines = new List<LogDto>();
        foreach (var e in Narration.Merged(r.Happened))
            if (Narration.Of(W, e) is { } l) lines.Add(Words.Log(l));
        foreach (var c in r.Changes) lines.Add(new LogDto(W.Minute, Narration.Change(c), c.Now == null ? "bad" : "plain", ChangeIcon(c)));
        lines = [.. lines.OrderBy(l => l.Minute)]; // stable: lines of one minute keep the order they happened in
        return new ReceiptDto("Morning", r.SinceMinute, W.Minute, r.Full, lines);
    }

    static string ChangeIcon(Change c) => c.Kind switch
    {
        ChangeKind.Fire => c.Now is "Cold" or "Embers" or null ? "embers" : "fire",
        ChangeKind.Pile => "ui/storage",
        ChangeKind.Carcass => "carcass",
        ChangeKind.Shelter => "shelter",
    };

    // ---- the view ----

    ViewDto BuildView()
    {
        _gen++;
        _verbs.Clear();
        if (Combat.EncounterOf(W, AgentId.Player) == null) _encounterLog.Clear();
        var b = new ViewBuilder(W, _gen);
        var player = W.Agent(AgentId.Player);
        var view = b.Build(_underway, _receipt, _log, _encounterLog) with
        {
            Look = _look is { } t ? Look(player, t) : null,
        };
        foreach (var (id, verb) in b.Verbs) _verbs[id] = (_, minutes, choice) => UnderwayFor(verb, minutes, choice);
        foreach (var (id, fight) in b.CombatVerbs) _verbs[id] = (to, _, _) => CombatUnderway(fight, to);
        _receipt = null; // shown once
        return view;
    }

    /// The tile looked at as its menu: who is there only while the player sees the tile, and of them only the groups the player
    /// notices, as the map shows them; never the player, whose panels are the page's own; a person's opinion of the player while
    /// they stand together.
    TileMenuDto Look(Agent player, TileId t)
    {
        bool inSight = t == player.Tile || Sight.InSight(W, player, t);
        var noticing = Noticing.Of(W, player);
        var noticed = inSight ? Company.GroupsAt(W, t).Where(g => noticing.Notices(g[0])).SelectMany(g => g).Select(a => a.Id).ToHashSet() : [];
        var sheet = MapView.Explored(W, player, t) ? TileSheet.Of(W, player, t) : null;
        return TileMenu.Of(W, t, sheet, a => a.Id != player.Id && noticed.Contains(a.Id), a => TileMenu.Mind(W, a),
            a => TileSheet.OpinionOfYou(W, player, a.Id, t));
    }

    /// The move as the verbs offer it; a Move takes the cell clicked, refused as Step would refuse it.
    Underway CombatUnderway(Verb v, CellDto? to)
    {
        var p = W.Agent(AgentId.Player);
        var act = (Fight)v.Activity;
        if (act.Action == CombatAction.Move) act = act with { To = to is { } c ? new Cell(c.X, c.Y) : throw new ArgumentException("Move needs a cell (to)") };
        var underway = new Underway(Names.Title(act.Action), "fight", act, 1, false, p.Tile, null);
        if (Sim.Refusal(W, act) is { } refused) underway.Finish("refused", refused.Reason);
        return underway;
    }
}
