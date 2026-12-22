using System.Text;
using System.Text.Json;
using Survival;
using Xunit;
using Xunit.Abstractions;

/// Records a band of people and the valley's animals for rebuild/Tools/SimReplay/settling.html, and prints what became of
/// them: who crossed, died or lives on, where, and the signs they left. It never gates:
/// SETTLING_REPLAY=1 SETTLING_OUT=/tmp/a.json dotnet test rebuild/Sim.Tests -c Release --filter SettlingReplayRecorder
/// SETTLING_PASS_DAYS is the settling pass's length, the game's own unless given, after which the player's game begins
/// and the run goes on to SETTLING_DAYS (30); 0 is no pass: the people live at the camp on the ordinary mind, for tuning it.
/// Also SETTLING_SEED (11), SETTLING_PEOPLE (20), SETTLING_FRAME (10 minutes) and SETTLING_LABEL.
public class SettlingReplayRecorder(ITestOutputHelper output)
{
    [Trait("Category", TestCategories.Slow)]
    [ReportFact("SETTLING_REPLAY")]
    public void Record()
    {
        string Env(string name, string otherwise) => Environment.GetEnvironmentVariable(name) ?? otherwise;
        int seed = int.Parse(Env("SETTLING_SEED", "11")), days = int.Parse(Env("SETTLING_DAYS", "30")), frameMinutes = int.Parse(Env("SETTLING_FRAME", "10"));
        int count = int.Parse(Env("SETTLING_PEOPLE", "20")), passDays = int.Parse(Env("SETTLING_PASS_DAYS", SettlingPass.Days.ToString()));
        string outPath = Env("SETTLING_OUT", Path.Combine(Path.GetTempPath(), "settling-replay.json"));

        var w = TestWorlds.New(seed);
        var map = Map.Of(w);
        var pass = passDays > 0 ? SettlingPass.Begin(w, count, passDays * 1440) : null;
        if (pass == null)
            for (int i = 0; i < count; i++) Npc.Spawn(w, map.Camp, map.Camp);
        var people = w.Agents.Values.Where(a => TestKit.IsNpc(a)).Select(a => a.Id).ToList();
        // A household is those who think well of each other when they set out.
        var households = people.Select(p => (First: p, All: people.Where(o => o == p || w.Agent(p).Mind.LearnedOpinions?.ContainsKey(o) == true).ToList()))
            .Where(h => h.All.Count > 1 && h.First == h.All[0]).Select(h => h.All).ToList();
        int width = map.Width, height = map.Height;
        var terrain = new byte[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) terrain[y * width + x] = (byte)map.TerrainAt(new TileId(x, y));

        var slots = new Dictionary<AgentId, int>();
        var slotSpecies = new List<int>();
        var frames = new MemoryStream();
        var frameIndex = new List<int>();
        var deaths = new List<object>();
        var arrivals = new List<object>();
        var arrived = new Dictionary<AgentId, int>();
        var died = new Dictionary<AgentId, (int Frame, string Cause, TileId Tile)>();
        var settled = new Dictionary<AgentId, (int Frame, TileId Tile)>();
        var settlings = new List<object>();
        var furthest = people.ToDictionary(p => p, _ => map.Camp.X);
        var dropped = new Dictionary<string, int>();
        var serving = new Dictionary<string, int>();
        // Trails are read off where each person stands frame by frame: the pass keeps its events to itself.
        var walked = new Dictionary<TileId, int>();
        var stoodOn = new Dictionary<AgentId, TileId>();

        int Slot(Agent a)
        {
            if (!slots.TryGetValue(a.Id, out int slot)) { slot = slots[a.Id] = slotSpecies.Count; slotSpecies.Add((int)a.Species); }
            return slot;
        }

        void Snap(int f)
        {
            frameIndex.Add((int)frames.Position);
            var shown = w.Agents.Values.Where(a => TestKit.IsAnimal(a) && Sim.IsAlive(a) || people.Contains(a.Id) && Sim.IsAlive(a)).OrderBy(a => a.Id).ToList();
            frames.Write(BitConverter.GetBytes((ushort)shown.Count));
            foreach (var a in shown)
            {
                frames.Write(BitConverter.GetBytes((ushort)Slot(a)));
                frames.WriteByte((byte)a.Tile.X);
                frames.WriteByte((byte)a.Tile.Y);
                if (a.Mind is Mind mind)
                {
                    byte doing = Doing(w, a, mind);
                    frames.WriteByte(doing);
                    frames.WriteByte((byte)Math.Clamp(Math.Round((a.Body.CoreTempF - 88) / 12 * 255), 0, 255));
                    string what = DoingNames[doing - 11];
                    serving[what] = serving.GetValueOrDefault(what) + 1;
                    furthest[a.Id] = Math.Max(furthest[a.Id], a.Tile.X);
                    if (pass == null && passDays > 0 && settled.TryAdd(a.Id, (f, a.Tile))) settlings.Add(new { f, slot = Slot(a), x = a.Tile.X, y = a.Tile.Y });
                    if (stoodOn.GetValueOrDefault(a.Id, map.Camp) != a.Tile) walked[a.Tile] = walked.GetValueOrDefault(a.Tile) + 1;
                    stoodOn[a.Id] = a.Tile;
                }
                else
                {
                    frames.WriteByte(10);
                    frames.WriteByte(0);
                }
            }
        }

        // What the valley held before anyone set out, so the signs are only what the travellers left.
        bool Pit(TileId t) => Fire.CurrentPitAt(w, t) != null;
        bool Pile(TileId t) => w.Tiles.TryGetValue(t, out var st) && st.Pile != null;
        IEnumerable<TileId> AllTiles() => Enumerable.Range(0, width * height).Select(i => new TileId(i % width, i / width));
        var pitsBefore = AllTiles().Where(Pit).ToHashSet();
        var pilesBefore = AllTiles().Where(Pile).ToHashSet();
        var sheltersBefore = w.Shelters.Keys.ToHashSet();
        var foragedBefore = w.Tiles.Where(t => t.Value.Pools != null).Select(t => t.Key).ToHashSet();
        var foragedBy = new HashSet<TileId>();
        string progress = Path.ChangeExtension(outPath, ".progress");

        var simClock = new System.Diagnostics.Stopwatch();
        Snap(0);
        int last = days * 1440 / frameMinutes, f = 0;
        for (f = 1; f <= last; f++)
        {
            simClock.Start();
            List<WorldEvent> events = [];
            if (pass != null) pass.Advance(frameMinutes);
            else events = Sim.Advance(w, frameMinutes).ToList();
            simClock.Stop();
            foreach (var e in events)
            {
                if (e is Gathered g && people.Contains(g.Who)) foragedBy.Add(g.Tile);
                if (e is NeedDropped d && people.Contains(d.Who))
                {
                    string key = $"{d.Goal} at {d.Priority}: {d.Reason}";
                    dropped[key] = dropped.GetValueOrDefault(key) + 1;
                }
                if (e is NeedStuck s && people.Contains(s.Who))
                {
                    string key = $"{s.Goal} at {s.Priority}: STUCK";
                    dropped[key] = dropped.GetValueOrDefault(key) + 1;
                }
            }
            foreach (var id in people.Where(p => !died.ContainsKey(p) && !arrived.ContainsKey(p)))
            {
                // The pass takes whoever reaches the far side out of the world; the dead stay where they fell.
                if (!w.Agents.TryGetValue(id, out var a))
                {
                    arrived[id] = f;
                    arrivals.Add(new { f, slot = slots[id] });
                    furthest[id] = map.Exit.X;
                }
                else if (!Sim.IsAlive(a))
                {
                    string cause = Body.CauseOfDeath(a.Body).What;
                    died[id] = (f, cause, a.Tile);
                    deaths.Add(new { f, slot = slots[id], x = a.Tile.X, y = a.Tile.Y, cause });
                }
            }
            if (pass is { Done: true })
            {
                pass.Finish();
                pass = null;
            }
            Snap(f);
            if (f * frameMinutes % 720 == 0) File.WriteAllText(progress, $"day {f * frameMinutes / 1440.0:0.0}: across {arrived.Count}, dead {died.Count}, furthest {furthest.Values.DefaultIfEmpty().Max()}\n");
            if (count > 0 && people.All(p => died.ContainsKey(p) || arrived.ContainsKey(p))) break;
        }
        int ended = Math.Min(f, last);

        int startMinute = Weather.MinuteOfDay(0);
        string Clock(int frame) => $"day {(frame * frameMinutes + startMinute) / 1440 + 1} {(frame * frameMinutes + startMinute) % 1440 / 60:00}:{(frame * frameMinutes + startMinute) % 60:00}";
        var text = new StringBuilder();
        text.AppendLine($"sim time {simClock.Elapsed.TotalSeconds:0.0} s over {ended * frameMinutes / 1440.0:0.0} days");
        text.AppendLine($"pass of {passDays} days, seed {seed}, {count} people, camp {map.Camp}, exit {map.Exit}, ended {Clock(ended)}");
        int settledAlive = settled.Keys.Count(p => !died.ContainsKey(p));
        text.AppendLine($"crossed {arrived.Count}, died {died.Count} ({settled.Keys.Count(died.ContainsKey)} of them after settling), settled and alive {settledAlive}, still marching {count - arrived.Count - died.Count - settledAlive}");
        // Who is left, grouped: each within ClusterTiles of another in its cluster.
        const int ClusterTiles = 10;
        var left = people.Where(p => w.Agents.TryGetValue(p, out var a) && Sim.IsAlive(a) && !arrived.ContainsKey(p)).Select(w.Agent).ToList();
        var clusters = new List<List<Agent>>();
        foreach (var a in left)
        {
            var joined = clusters.Where(c => c.Exists(b => MapGen.Manhattan(a.Tile, b.Tile) <= ClusterTiles)).ToList();
            var merged = joined.SelectMany(c => c).Append(a).ToList();
            clusters.RemoveAll(joined.Contains);
            clusters.Add(merged);
        }
        text.AppendLine($"left in the valley: {left.Count} alive in {clusters.Count} clusters ({string.Join(", ", clusters.OrderByDescending(c => c.Count).Select(c => $"{c.Count} near {c[0].Tile.X},{c[0].Tile.Y}"))})");
        var kept = households.Select(h => h.Where(p => left.Exists(a => a.Id == p)).Select(w.Agent).ToList()).Where(h => h.Count >= 2).ToList();
        if (households.Count > 0)
            text.AppendLine($"households with two or more left: {kept.Count}; all within 3 tiles of each other: {kept.Count(h => h.TrueForAll(a => h.TrueForAll(b => MapGen.Manhattan(a.Tile, b.Tile) <= 3)))}; " +
                $"sharing one camp: {kept.Count(h => h.Select(a => (a.Mind).Camp).Distinct().Count() == 1)}");
        foreach (var id in people)
        {
            string name = Names.Person(w, id);
            string fate = arrived.TryGetValue(id, out int af) ? $"crossed {Clock(af)}"
                : died.TryGetValue(id, out var dd) ? $"died {Clock(dd.Frame)} at {dd.Tile.X},{dd.Tile.Y} of {dd.Cause}{(settled.ContainsKey(id) ? " (had settled)" : "")}"
                : settled.TryGetValue(id, out var ss) ? $"settled {Clock(ss.Frame)}; alive at {w.Agent(id).Tile.X},{w.Agent(id).Tile.Y}, camp {(w.Agent(id).Mind).Camp!.Value.X},{(w.Agent(id).Mind).Camp!.Value.Y}, fat {w.Agent(id).Body.FatKg:0.0} kg"
                : $"alive at {w.Agent(id).Tile.X},{w.Agent(id).Tile.Y}";
            int house = households.FindIndex(h => h.Contains(id));
            text.AppendLine($"  {(house < 0 ? "" : $"h{house + 1} "),-4}{name,-8} furthest x {furthest[id],3}  {fate}");
        }
        var signs = new List<(string kind, int x, int y, string what)>();
        void Sign(string kind, TileId t, string what) => signs.Add((kind, t.X, t.Y, what));
        foreach (var t in AllTiles().Where(t => Pit(t) && !pitsBefore.Contains(t))) Sign("fire", t, "a fire pit");
        foreach (var t in AllTiles().Where(t => Pile(t) && !pilesBefore.Contains(t)))
            Sign("pile", t, string.Join(", ", Enum.GetValues<Resource>().Select(r => (R: r, Kg: Items.Have(w.Tiles[t].Pile!, r))).Where(r => r.Kg > 0.005).OrderByDescending(r => r.Kg).Take(4).Select(r => $"{r.Kg:0.0#} kg {r.R}")));
        foreach (var t in w.Shelters.Keys.Where(t => !sheltersBefore.Contains(t))) Sign("shelter", t, "a shelter");
        foreach (var (_, dd) in died) Sign("body", dd.Tile, dd.Cause);
        foreach (var id in settled.Keys.Where(p => !died.ContainsKey(p))) Sign("camp", (w.Agent(id).Mind).Camp!.Value, $"{Names.Person(w, id)}'s camp");
        int fresh = 0;
        foreach (var t in walked.Keys)
            if (Tracks.Read(w, t).FirstOrDefault(x => x.Maker == Species.Human) is { } track) { fresh++; Sign("track", t, $"human tracks, {track.FreshnessPct:0%} fresh"); }
        text.AppendLine($"signs left by the end: {signs.Count(x => x.kind == "fire")} fire pits, {signs.Count(x => x.kind == "pile")} piles, " +
            $"{signs.Count(x => x.kind == "shelter")} shelters, {died.Count} bodies, {walked.Count} tiles walked ({fresh} still show human tracks), {foragedBy.Count} tiles foraged after the pass");
        text.AppendLine("person-frames by what they were doing:");
        foreach (var (k, v) in serving.OrderByDescending(x => x.Value)) text.AppendLine($"  {v,7}  {k}");
        text.AppendLine("needs passed over or stuck, after the pass:");
        foreach (var (k, v) in dropped.OrderByDescending(x => x.Value).Take(25)) text.AppendLine($"  {v,7}  {k}");
        output.WriteLine(text.ToString());
        File.WriteAllText(Path.ChangeExtension(outPath, ".txt"), text.ToString());

        File.WriteAllText(outPath, JsonSerializer.Serialize(new
        {
            label = Env("SETTLING_LABEL", $"seed {seed}"),
            seed,
            frameMinutes,
            width,
            height,
            camp = new[] { map.Camp.X, map.Camp.Y },
            exit = new[] { map.Exit.X, map.Exit.Y },
            species = Enum.GetNames<Species>(),
            terrain = Convert.ToBase64String(terrain),
            slotSpecies,
            names = people.ToDictionary(p => slots[p].ToString(), p => Names.Person(w, p)),
            households = households.Select(h => h.Select(p => slots[p])),
            frames = Convert.ToBase64String(frames.ToArray()),
            frameIndex,
            deaths,
            arrivals,
            settlings,
            startMinute,
            settleDay = passDays,
            signs = signs.Select(x => new { x.kind, x.x, x.y, x.what }),
            walked = walked.Select(x => new[] { x.Key.X, x.Key.Y, x.Value }),
            summary = text.ToString(),
        }));
    }

    static readonly string[] DoingNames = ["Marching", "Warmth", "Water", "Food", "Asleep", "Health", "Rest", "Dirty", "Idle", "Across"];

    /// 11 marching, 12 warmth (fuel, fire), 13 water, 14 food, 15 asleep, 16 health, 17 rest (awake), 18 washing, 19 idle.
    /// Marching is read as a decision that serves no stat while the pass has them on the march.
    static byte Doing(World w, Agent a, Mind mind)
    {
        if (a.Doing?.Activity is Sleep) return 15;
        return mind.LastDecision?.Serves?.Kind switch
        {
            GoalKind.Warmth => 12,
            GoalKind.Water => 13,
            GoalKind.Food => 14,
            GoalKind.Health => 16,
            GoalKind.Rest => 17,
            GoalKind.Dirty => 18,
            _ => SettlingPass.MarchOf(w, a.Id) != null ? (byte)11 : (byte)19,
        };
    }
}
