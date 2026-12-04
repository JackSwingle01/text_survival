using System.Text;
using System.Text.Json;
using Survival;
using Xunit;
using Xunit.Abstractions;

/// PROTOTYPE (migration): throwaway. Sends MIGRATION_PEOPLE (20) NPCs from the starting camp to the far side of the pass under
/// one MarchRule and records them, and the animals, for rebuild/Tools/SimReplay/migration.html. It never gates:
/// MIGRATION_REPLAY=1 MIGRATION_RULE=DayMarch MIGRATION_OUT=/tmp/b.json dotnet test rebuild/Sim.Tests -c Release --filter MigrationReplayRecorder
/// Also MIGRATION_SEED (11), MIGRATION_DAYS (30, the most it runs) and MIGRATION_FRAME (10 minutes).
public class MigrationReplayRecorder(ITestOutputHelper output)
{
    [Trait("Category", TestCategories.Slow)]
    [ReportFact("MIGRATION_REPLAY")]
    public void Record()
    {
        string Env(string name, string otherwise) => Environment.GetEnvironmentVariable(name) ?? otherwise;
        int seed = int.Parse(Env("MIGRATION_SEED", "11")), days = int.Parse(Env("MIGRATION_DAYS", "30")), frameMinutes = int.Parse(Env("MIGRATION_FRAME", "10"));
        int count = int.Parse(Env("MIGRATION_PEOPLE", "20"));
        var rule = Enum.Parse<MarchRule>(Env("MIGRATION_RULE", "TopWant"));
        // Whoever has not crossed by the end of this day gives up the march and lives where they stand (0: never).
        int settleDay = int.Parse(Env("MIGRATION_SETTLE_DAY", "10"));
        // People a household (0: everyone travels alone). Sizes run 2, 3, 4, 2, 3, 4... up to this.
        int household = int.Parse(Env("MIGRATION_HOUSEHOLD", "0"));
        string outPath = Env("MIGRATION_OUT", Path.Combine(Path.GetTempPath(), "migration-replay.json"));

        var w = TestWorlds.New(seed);
        var map = Map.Of(w);
        // The companion the world starts with stays home; the travellers are new.
        var people = new List<AgentId>();
        for (int i = 0; i < count; i++)
        {
            var id = Npc.Spawn(w, map.Camp, map.Camp);
            var mind = (NpcMind)w.Agent(id).Mind;
            if (Env("MIGRATION_NO_MARCH", "0") != "1") mind.March = rule;
            if (settleDay > 0) mind.MarchLastDay = settleDay;
            people.Add(id);
        }
        var households = new List<List<AgentId>>();
        for (int i = 0, size = household >= people.Count ? household : 2; household > 0 && i < people.Count; i += size, size = size >= household ? 2 : size + 1)
        {
            var members = people.Skip(i).Take(size).ToList();
            households.Add(members);
            foreach (var id in members)
            {
                var mind = (NpcMind)w.Agent(id).Mind;
                mind.Household = true;
                foreach (var other in members.Where(m => m != id)) mind.Familiar[other] = HouseholdFamiliarity;
            }
        }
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

        int Slot(Agent a)
        {
            if (!slots.TryGetValue(a.Id, out int slot)) { slot = slots[a.Id] = slotSpecies.Count; slotSpecies.Add((int)a.Species); }
            return slot;
        }

        void Snap(int f)
        {
            frameIndex.Add((int)frames.Position);
            var shown = w.Agents.Values.Where(a => a.Mind is HerdMind && Sim.IsAlive(a) || people.Contains(a.Id) && Sim.IsAlive(a)).OrderBy(a => a.Id).ToList();
            frames.Write(BitConverter.GetBytes((ushort)shown.Count));
            foreach (var a in shown)
            {
                frames.Write(BitConverter.GetBytes((ushort)Slot(a)));
                frames.WriteByte((byte)a.Tile.X);
                frames.WriteByte((byte)a.Tile.Y);
                if (a.Mind is NpcMind mind)
                {
                    byte doing = arrived.ContainsKey(a.Id) || a.Tile == map.Exit ? (byte)20 : Doing(a, mind);
                    frames.WriteByte(doing);
                    frames.WriteByte((byte)Math.Clamp(Math.Round((a.Body.CoreTempF - 88) / 12 * 255), 0, 255));
                    string what = DoingNames[doing - 11];
                    serving[what] = serving.GetValueOrDefault(what) + 1;
                    furthest[a.Id] = Math.Max(furthest[a.Id], a.Tile.X);
                    if (a.Tile == map.Exit && arrived.TryAdd(a.Id, f)) arrivals.Add(new { f, slot = Slot(a) });
                    else if (mind.March == null && !arrived.ContainsKey(a.Id) && settled.TryAdd(a.Id, (f, a.Tile))) settlings.Add(new { f, slot = Slot(a), x = a.Tile.X, y = a.Tile.Y });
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
        var walked = new Dictionary<TileId, int>();
        var foragedBy = new HashSet<TileId>();
        string progress = Path.ChangeExtension(outPath, ".progress");

        var simClock = new System.Diagnostics.Stopwatch();
        Snap(0);
        int last = days * 1440 / frameMinutes, f = 0;
        for (f = 1; f <= last; f++)
        {
            simClock.Start();
            var events = Sim.Advance(w, frameMinutes).ToList();
            simClock.Stop();
            foreach (var e in events)
            {
                if (e is Moved mv && people.Contains(mv.Who)) walked[mv.To] = walked.GetValueOrDefault(mv.To) + 1;
                if (e is Gathered g && people.Contains(g.Who)) foragedBy.Add(g.Tile);
                if (e is NeedDropped d && people.Contains(d.Who))
                {
                    string key = $"{d.Stat} at {d.Priority}: {d.Reason}";
                    dropped[key] = dropped.GetValueOrDefault(key) + 1;
                }
                if (e is NeedStuck s && people.Contains(s.Who))
                {
                    string key = $"{s.Stat} at {s.Priority}: STUCK";
                    dropped[key] = dropped.GetValueOrDefault(key) + 1;
                }
            }
            foreach (var id in people.Where(p => !died.ContainsKey(p) && !arrived.ContainsKey(p)))
            {
                if (w.Agents.TryGetValue(id, out var a) && Sim.IsAlive(a)) continue;
                string cause = a != null ? Body.CauseOfDeath(a.Body).What : "gone";
                var tile = a?.Tile ?? map.Camp;
                died[id] = (f, cause, tile);
                deaths.Add(new { f, slot = slots[id], x = tile.X, y = tile.Y, cause });
            }
            Snap(f);
            // The far side is the map's edge: whoever reaches it has left the valley.
            foreach (var id in arrived.Keys.Where(w.Agents.ContainsKey).ToList()) Agents.Remove(w, id);
            if (f * frameMinutes % 720 == 0) File.WriteAllText(progress, $"day {f * frameMinutes / 1440.0:0.0}: across {arrived.Count}, dead {died.Count}, furthest {furthest.Values.DefaultIfEmpty().Max()}\n");
            if (count > 0 && people.All(p => died.ContainsKey(p) || arrived.ContainsKey(p))) break;
        }
        int ended = Math.Min(f, last);

        int startMinute = Weather.MinuteOfDay(0);
        string Clock(int frame) => $"day {(frame * frameMinutes + startMinute) / 1440 + 1} {(frame * frameMinutes + startMinute) % 1440 / 60:00}:{(frame * frameMinutes + startMinute) % 60:00}";
        var text = new StringBuilder();
        text.AppendLine($"sim time {simClock.Elapsed.TotalSeconds:0.0} s over {ended * frameMinutes / 1440.0:0.0} days");
        text.AppendLine($"rule {rule}, seed {seed}, {count} people, camp {map.Camp}, exit {map.Exit}, ended {Clock(ended)}");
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
                $"sharing one camp: {kept.Count(h => h.Select(a => ((NpcMind)a.Mind).Camp).Distinct().Count() == 1)}");
        foreach (var id in people)
        {
            string name = Names.Person(w, id);
            string fate = arrived.TryGetValue(id, out int af) ? $"crossed {Clock(af)}"
                : died.TryGetValue(id, out var dd) ? $"died {Clock(dd.Frame)} at {dd.Tile.X},{dd.Tile.Y} of {dd.Cause}{(settled.ContainsKey(id) ? " (had settled)" : "")}"
                : settled.TryGetValue(id, out var ss) ? $"settled {Clock(ss.Frame)}; alive at {w.Agent(id).Tile.X},{w.Agent(id).Tile.Y}, camp {((NpcMind)w.Agent(id).Mind).Camp.X},{((NpcMind)w.Agent(id).Mind).Camp.Y}, fat {w.Agent(id).Body.FatKg:0.0} kg"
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
        foreach (var id in settled.Keys.Where(p => !died.ContainsKey(p))) Sign("camp", ((NpcMind)w.Agent(id).Mind).Camp, $"{Names.Person(w, id)}'s camp");
        int fresh = 0;
        foreach (var t in walked.Keys)
            if (Tracks.Read(w, t).FirstOrDefault(x => x.Maker == Species.Human) is { } track) { fresh++; Sign("track", t, $"human tracks, {track.FreshnessPct:0%} fresh"); }
        text.AppendLine($"signs left by the end: {signs.Count(x => x.kind == "fire")} fire pits, {signs.Count(x => x.kind == "pile")} piles, " +
            $"{signs.Count(x => x.kind == "shelter")} shelters, {died.Count} bodies, {walked.Count} tiles walked ({fresh} still show human tracks), {foragedBy.Count} tiles foraged");
        text.AppendLine("person-frames by what they were doing:");
        foreach (var (k, v) in serving.OrderByDescending(x => x.Value)) text.AppendLine($"  {v,7}  {k}");
        text.AppendLine("needs passed over or stuck:");
        foreach (var (k, v) in dropped.OrderByDescending(x => x.Value).Take(25)) text.AppendLine($"  {v,7}  {k}");
        output.WriteLine(text.ToString());
        File.WriteAllText(Path.ChangeExtension(outPath, ".txt"), text.ToString());

        File.WriteAllText(outPath, JsonSerializer.Serialize(new
        {
            label = Env("MIGRATION_LABEL", rule.ToString()),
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
            settleDay,
            signs = signs.Select(x => new { x.kind, x.x, x.y, x.what }),
            walked = walked.Select(x => new[] { x.Key.X, x.Key.Y, x.Value }),
            summary = text.ToString(),
        }));
    }

    const double HouseholdFamiliarity = 0.8;

    static readonly string[] DoingNames = ["Marching", "Warmth", "Water", "Food", "Asleep", "Health", "Rest", "Dirty", "Idle", "Across"];

    /// 11 marching, 12 warmth (fuel, fire), 13 water, 14 food, 15 asleep, 16 health, 17 rest (awake), 18 washing, 19 idle; 20 is across.
    static byte Doing(Agent a, NpcMind mind)
    {
        if (a.Doing?.Activity is Sleep) return 15;
        if (mind.Marching) return 11;
        return mind.LastDecision?.Serves switch
        {
            Stat.Warmth => 12,
            Stat.Water => 13,
            Stat.Food => 14,
            Stat.Health => 16,
            Stat.Rest => 17,
            Stat.Dirty => 18,
            _ => 19,
        };
    }
}
