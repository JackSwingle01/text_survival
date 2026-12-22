using System.Text.Json;
using Survival;
using Xunit;

/// Records a valley for the replay page (rebuild/Tools/SimReplay): every animal's tile, what it is doing and its hunger each
/// SIM_REPLAY_FRAME minutes (10), forage left per tile every 4 hours, moves and kills. It records the code it runs on, so two
/// builds (two branches, or a rule switched off locally) recorded alike are compared side by side. It never gates:
/// SIM_REPLAY=1 SIM_REPLAY_OUT=/tmp/a.json SIM_REPLAY_LABEL="main" dotnet test rebuild/Sim.Tests -c Release --filter SimReplayRecorder
/// Also SIM_REPLAY_SEED (17) and SIM_REPLAY_DAYS (15).
public class SimReplayRecorder
{
    [Trait("Category", TestCategories.Slow)]
    [ReportFact("SIM_REPLAY")]
    public void Record()
    {
        int seed = int.Parse(Environment.GetEnvironmentVariable("SIM_REPLAY_SEED") ?? "17");
        int days = int.Parse(Environment.GetEnvironmentVariable("SIM_REPLAY_DAYS") ?? "15");
        int frameMinutes = int.Parse(Environment.GetEnvironmentVariable("SIM_REPLAY_FRAME") ?? "10");
        int forageEvery = Math.Max(1, 240 / frameMinutes);
        string outPath = Environment.GetEnvironmentVariable("SIM_REPLAY_OUT") ?? Path.Combine(Path.GetTempPath(), "sim-replay.json");

        var w = TestWorlds.New(seed);
        var map = Map.Of(w);
        int width = map.Width, height = map.Height;
        var terrain = new byte[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) terrain[y * width + x] = (byte)map.TerrainAt(new TileId(x, y));

        var slots = new Dictionary<AgentId, int>();
        var slotSpecies = new List<int>();
        var frames = new MemoryStream();
        var frameIndex = new List<int>();
        var forage = new List<string>();
        var moves = new List<int[]>();
        var kills = new List<object>();
        int speciesCount = Enum.GetValues<Species>().Length;

        void Snap()
        {
            frameIndex.Add((int)frames.Position);
            var living = w.Agents.Values.Where(a => TestKit.IsAnimal(a) && Sim.IsAlive(a)).OrderBy(a => a.Id).ToList();
            frames.Write(BitConverter.GetBytes((ushort)living.Count));
            foreach (var a in living)
            {
                if (!slots.TryGetValue(a.Id, out int slot)) { slot = slots[a.Id] = slotSpecies.Count; slotSpecies.Add((int)a.Species); }
                frames.Write(BitConverter.GetBytes((ushort)slot));
                frames.WriteByte((byte)a.Tile.X);
                frames.WriteByte((byte)a.Tile.Y);
                frames.WriteByte(Doing(a.Mind));
                frames.WriteByte((byte)Math.Clamp(Math.Round(Fauna.Hunger(a) * 255), 0, 255));
            }
        }

        // Pools.At only fills a cache derived from the seed, so reading every tile changes nothing in the run.
        void SnapForage()
        {
            var left = new byte[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var t = new TileId(x, y);
                    if (Pools.At(w, t) is not [ForagePool pool, ..] || pool.Items.Count == 0) continue;
                    var fodder = pool.Items.Select(i => (Fodder)i.Resource).Concat(Enum.GetValues<Pasture>().Where(f => pool.Pasture[f] > 0).Select(f => (Fodder)f));
                    double l = fodder.Average(f => 1 - Pools.GrazedLevel(w, new PoolId(t, 0), f));
                    left[y * width + x] = (byte)Math.Clamp(1 + Math.Round(l * 254), 1, 255);
                }
            forage.Add(Convert.ToBase64String(left));
        }

        Snap();
        SnapForage();
        for (int f = 1; f <= days * 1440 / frameMinutes; f++)
        {
            var perSpecies = new int[speciesCount];
            foreach (var e in Sim.Advance(w, frameMinutes))
            {
                if (e is Moved mv && w.Agents.TryGetValue(mv.Who, out var mover) && TestKit.IsAnimal(mover)) perSpecies[(int)mover.Species]++;
                if (e is Killed k && k.Species != Species.Human)
                    kills.Add(new { f, x = k.Tile.X, y = k.Tile.Y, s = (int)k.Species, by = k.By is AgentId by && w.Agents.TryGetValue(by, out var killer) ? (int)killer.Species : -1 });
            }
            moves.Add(perSpecies);
            Snap();
            if (f % forageEvery == 0) SnapForage();
        }

        File.WriteAllText(outPath, JsonSerializer.Serialize(new
        {
            label = Environment.GetEnvironmentVariable("SIM_REPLAY_LABEL") ?? "",
            seed,
            days,
            frameMinutes,
            forageEvery,
            width,
            height,
            species = Enum.GetNames<Species>(),
            terrainNames = Enum.GetNames<Terrain>(),
            terrain = Convert.ToBase64String(terrain),
            slotSpecies,
            frames = Convert.ToBase64String(frames.ToArray()),
            frameIndex,
            forage,
            moves,
            kills,
        }));
    }

    /// What an animal is doing, as the page colours it: 0 grazing, 1 a step taken while grazing (a food Want), 2 to food,
    /// 3 to water or drinking, 4 resting, 5 to rest, 6 fleeing, 7 hunting, 8 feeding, 9 other travel, 10 other.
    static byte Doing(Mind m)
    {
        if (Fauna.Fleeing(m)) return 6;
        return m.Choice switch
        {
            Hunt => 7,
            Eat { From.Kind: LocationFeatureKind.Pool } => 0,
            Eat => 8,
            Drink => 3,
            Travel when m.Plan is { Goal.Kind: GoalKind.Food, Priority: Priority.Want } => 1,
            Travel when m.Plan is { } p => p.Goal.Kind switch { GoalKind.Food => 2, GoalKind.Water => 3, GoalKind.Rest => 5, _ => 9 },
            Travel => 9,
            Rest or Sleep or Wait => 4,
            _ => 10,
        };
    }
}
