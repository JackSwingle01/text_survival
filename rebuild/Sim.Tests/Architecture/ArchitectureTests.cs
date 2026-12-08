using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Survival.Tests;

/// The core stays deterministic and headless: no UI, no async, no threads.
public class ArchitectureTests
{
    static readonly string[] ForbiddenPatterns =
    [
        @"\bRaylib", @"\bImGui", @"\brlImGui", @"\bSystem\.Threading\b", @"\basync\b", @"\bawait\b",
        @"\bTask\b", @"\bValueTask\b", @"\bThread\b", @"\bParallel\b", @"\bDateTime\b", @"\bEnvironment\.TickCount",
        // Determinism: every random draw goes through World.Rng, and nothing hashes by process-random seeds.
        @"\bSystem\.Random\b", @"\bnew Random\b", @"\bRandom\.Shared\b", @"\bGuid\.NewGuid\b", @"\.GetHashCode\(",
    ];

    internal static string SimSourceDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "Sim");
            if (File.Exists(Path.Combine(candidate, "Sim.csproj"))) return candidate;
        }
        throw new DirectoryNotFoundException("Could not find rebuild/Sim above " + AppContext.BaseDirectory);
    }

    /// Every Sim source file, in every folder, without the build's output.
    internal static IEnumerable<string> SimFiles() =>
        Directory.EnumerateFiles(SimSourceDir(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Order(StringComparer.Ordinal);

    /// A Sim source file by name, whichever folder holds it: names are unique across Sim, so a file can move
    /// between folders without the checks that read it by name.
    internal static string SimFile(string name) => SimFiles().Single(f => Path.GetFileName(f) == name);

    /// The one decide's files (Deciding's partials, one a goal or a stage).
    internal static IEnumerable<string> DecidingFiles() =>
        SimFiles().Where(f => f.Contains($"{Path.DirectorySeparatorChar}Minds{Path.DirectorySeparatorChar}Deciding{Path.DirectorySeparatorChar}"));

    [Fact]
    public void SimFileNames_AreUniqueAcrossFolders()
    {
        var twice = SimFiles().GroupBy(Path.GetFileName).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(twice.Count == 0, "Sim files that share a name: " + string.Join(", ", twice));
    }

    [Fact]
    public void SimSource_HasNoUiAsyncOrThreading()
    {
        var violations = SimFiles()
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, i, line)))
            .SelectMany(x => ForbiddenPatterns.Where(p => Regex.IsMatch(x.line, p))
                .Select(p => $"{Path.GetFileName(x.f)}:{x.i + 1} matches {p}: {x.line.Trim()}"))
            .ToList();
        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }

    [Fact]
    public void SimAssembly_ReferencesNoUiAssembly()
    {
        var refs = typeof(World).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? "").ToList();
        Assert.DoesNotContain(refs, n => n.Contains("Raylib") || n.Contains("ImGui"));
    }
    /// Work reads the fire (light, a fire to cook on); the fire must not read work back, or the two
    /// systems become one. The ability context both use lives with the light it depends on.
    [Fact]
    public void Fire_DoesNotDependOnWork()
    {
        var uses = File.ReadLines(SimFile("Fire.cs"))
            .Select((line, i) => (line, i)).Where(x => !x.line.TrimStart().StartsWith("//") && Regex.IsMatch(x.line, @"\bWork\."))
            .Select(x => $"Fire.cs:{x.i + 1}: {x.line.Trim()}").ToList();
        Assert.True(uses.Count == 0, string.Join("\n", uses));
    }

    /// Review 9: a herd's feeding wrote the carcass's meat directly. What is left on a carcass changes
    /// only through Carcasses, so butchering's ledgers and anything else it keeps cannot be skipped.
    [Fact]
    public void OnlyCarcasses_ChangesWhatIsLeftOnACarcass()
    {
        var writes = SimFiles().Where(f => Path.GetFileName(f) != "Carcass.cs")
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, line, i)))
            .Where(x => !x.line.TrimStart().StartsWith("//") && Regex.IsMatch(x.line, @"\.Remaining(\[[^\]]*\]\s*[-+*/]?=[^=]|\.(Add|Remove|Clear|TryAdd)\()"))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}: {x.line.Trim()}").ToList();
        Assert.True(writes.Count == 0, string.Join("\n", writes));
    }

    /// One exposure calculation (decision 2026-11-21, emergent-world-design §3.4): only Exposure.cs
    /// combines the sky with a tile's wind, cover or cold, or a pit's walls or a shelter's (there is no wind chill: a body's
    /// wind is in its heat loss). Each rule names the members (file and member, not the whole file) that may still say it and
    /// why; anything else that does is a second exposure model, such as tile wind reaching
    /// only the chill. An allowance covers one member, so anything new elsewhere in its file fails.
    static readonly (string Pattern, string What, (string File, string Member, string Why)[] Allowed)[] ExposureRules =
    [
        (@"\bMap\.WindFactor\(", "reads a tile's wind factor",
            [("Map.cs", "WindFactor", "its definition"),
             ("Ground.cs", "ClassOf", "the key of a tile's ground class, not a wind")]),
        (@"\bMap\.OverheadCover\(", "reads a tile's overhead cover",
            [("Map.cs", "OverheadCover", "its definition"),
             ("Ground.cs", "ClassOf", "the ground class key")]),
        (@"\bMap\.TemperatureDeltaF\(", "reads a tile's own cold",
            [("Map.cs", "TemperatureDeltaF", "its definition"),
             ("Ground.cs", "ClassOf", "the ground class key")]),
        (@"\.TemperatureF\s*[-+]", "adds to the sky's air", []),
        (@"[-+]\s*[\w.]*\.TemperatureF\b(?!\s*\()", "adds to the sky's air", []),
        (@"\.WindMph\b", "reads the wind in mph", []),
        (@"\(1 - [^()]*(WindProtectionLevel|WallsLevel|\.WindLevel)\)", "cuts a wind by walls or shelter", []),
        (@"(?i)\.WindLevel\s*\*[^;]*(WindFactor|tileWind)|(WindFactor|tileWind)\w*\s*(\([^)]*\))?\s*\*[^;]*\.WindLevel\b",
            "scales the sky's wind by a tile's", []),
        (@"\b(WeatheredAirF|ShelterStep|SiteAirF|WindAt)\(", "calls exposure's parts directly", []),
        // Planning reads of the sky are allowed where listed: they ask what the weather will do to a walk,
        // through Exposure, and routing them through Exposure.At would build a whole exposure per question.
        (@"\bWeather\.At\(", "reads the sky directly",
            [("Travel.cs", "Begin", "a crossing's injury risk against the sky"),
             ("Trip.cs", "Time", "the same crossing previewed before it starts, against the same sky"),
             ("Trip.cs", "Risk", "the same crossing's injury risk previewed, against the sky Begin fixes it by"),
             ("Trip.cs", "StepMinutes", "the same crossing's minutes for a planner, kept for the minute"),
             ("Trip.cs", "MinutesNow", "each minute of a crossing priced against that minute's sky (Traversal.Advance)"),
             ("Trip.cs", "Routes", "the same crossings' minutes for a route search, under the one sky of its minute"),
             ("Sight.cs", "BudgetTiles", "how far a person can see: the weather's visibility, nothing about warmth"),
             ("Noticing.cs", "WindNow", "which way scent carries: the wind's heading, nothing about warmth"),
             ("Clues.cs", "Place", "what a forager notices: wind, rain and hard frost as signs on the ground, nothing about warmth")]),
    ];

    /// A member declaration: modifiers, a type (a tuple included), a name, its parameters. Not a statement or a call.
    internal static readonly Regex MemberDeclaration = new(
        @"^\s*(?!(?:if|else|while|for|foreach|switch|return|using|catch|lock|new|throw|yield|case|await)\b)" +
        @"(?:(?:public|internal|private|protected|static|readonly|override|sealed|partial|virtual|abstract)\s+)*" +
        @"(?:[\w<>\[\],.?]+|\([^)]*\)\??)\s+(\w+)\s*(?:<[^>]*>)?\s*(?:\(|=>)");

    /// The exposure rules' breaches in one file's lines.
    internal static List<string> ExposureViolations(string file, IEnumerable<string> lines) => Violations(ExposureRules, file, lines);

    /// The rule breaches in one file's lines, each with the member it is in (the nearest declaration at or above it).
    static List<string> Violations((string Pattern, string What, (string File, string Member, string Why)[] Allowed)[] rules, string file, IEnumerable<string> lines)
    {
        var violations = new List<string>();
        string member = "";
        int i = 0;
        foreach (var line in lines)
        {
            i++;
            if (MemberDeclaration.Match(line) is { Success: true } decl) member = decl.Groups[1].Value;
            if (line.TrimStart().StartsWith("//")) continue;
            foreach (var r in rules)
                if (Regex.IsMatch(line, r.Pattern) && !r.Allowed.Any(a => a.File == file && a.Member == member))
                    violations.Add($"{file}:{i} ({member}) {r.What}: {line.Trim()}");
        }
        return violations;
    }

    [Fact]
    public void OnlyExposure_CombinesSkyTileShelterAndFire()
    {
        var violations = SimFiles()
            .Where(f => Path.GetFileName(f) != "Exposure.cs")
            .SelectMany(f => ExposureViolations(Path.GetFileName(f), File.ReadLines(f)))
            .ToList();
        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }

    /// The rules catch a second exposure model however it is written, and an allowance covers only its own member.
    [Theory]
    [InlineData("        double t = deltaF + sky.TemperatureF;")]
    [InlineData("        double t = sky.TemperatureF + deltaF;")]
    [InlineData("        if (sky.WindLevel > 0.5) multiplier *= 1 + sky.WindLevel * 0.3 * Map.WindFactor(m, tile);")]
    [InlineData("        double wind = tileWind * sky.WindLevel;")]
    [InlineData("        double wind = Map.WindFactor(m, tile) * s.WindLevel;")]
    [InlineData("        double w = s.WindLevel * (1 - pit.WallsLevel);")]
    [InlineData("        var sky = Weather.At(world, world.Minute);")]
    public void ExposureRules_CatchASecondModel(string body)
    {
        string[] lines = ["    static double Forecast(World world, TileId tile)", "    {", body, "    }"];
        Assert.NotEmpty(ExposureViolations("Warmth.cs", lines));
        // Allowed in Noticing.WindNow, which reads the wind's heading; not in another member of the same file.
        string[] scent = ["    static double WindNow(World world, long minute)", "    {", "        var sky = Weather.At(world, minute);", "    }",
                          "    static double Other(World world)", "    {", "        var sky = Weather.At(world, 0);", "    }"];
        Assert.Equal(["Noticing.cs:7 (Other) reads the sky directly: var sky = Weather.At(world, 0);"], ExposureViolations("Noticing.cs", scent));
    }

    /// One noticing model (decision 2026-11-29 "One noticing model for every agent", 2026-12-04 "Noticing starts at map
    /// scale"): only Noticing.cs decides whether a watcher notices an agent or a food source. Each rule names the members
    /// that may still say it and why; anything else that does is a second noticing model. Not a ratchet: combat's
    /// allowance goes when combat is rebuilt (#59), not on a daily burn-down.
    /// Declared before the rules that read it: static fields start in order.
    static readonly (string File, string Member, string Why)[] SpeciesLoading =
    [
        ("Content.Tables.cs", "ToStats", "the species table's loading"),
        ("Content.Tables.cs", "SpeciesProblems", "the species table's loading: its checks"),
    ];

    static readonly (string Pattern, string What, (string File, string Member, string Why)[] Allowed)[] NoticingRules =
    [
        (@"\bSight\.Sees\(", "casts a sight ray at a target", []),
        (@"\bScent\.ReachTiles\(", "works out how far a scent reaches", []),
        (@"\bScent\.WindFactor\(", "works out how the wind carries a scent", []),
        (@"\bScent\.OfHerd\(", "reads a herd's scent", []),
        (@"\bScent\.OfFoodIn\(", "reads a food store's scent", []),
        (@"\bScent\.OfCache\(", "reads a cache's scent", []),
        (@"\bCarcasses\.Scent\(", "reads a carcass's scent", []),
        (@"\.SmellFactor\b", "reads a nose", SpeciesLoading),
        (@"\.PerceptionFactor\b", "reads a sight's perception",
            [.. SpeciesLoading, ("Food.cs", "RoamTiles", "how far an animal roams, not noticing")]),
        (@"\.StealthFactor\b", "reads a target's stealth",
            [.. SpeciesLoading, ("Fauna.cs", "PreyNotices", "combat's pack-hunt roll, until the combat rebuild (#59)")]),
    ];

    [Fact]
    public void OnlyNoticing_DecidesWhoNotices()
    {
        var violations = SimFiles()
            .Where(f => Path.GetFileName(f) != "Noticing.cs")
            .SelectMany(f => Violations(NoticingRules, Path.GetFileName(f), File.ReadLines(f)))
            .ToList();
        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }

    /// The rules catch a second noticing model however it is written, and an allowance covers only its own member.
    [Theory]
    [InlineData("        return Sight.Sees(world, animal.Tile, threat.Tile, 11);")]
    [InlineData("        double reach = Scent.ReachTiles(level, row.SmellFactor, 1);")]
    [InlineData("        double reach = 6 * Scent.OfHerd(world, t, s) * Scent.WindFactor(wind, t, animal.Tile);")]
    [InlineData("        bool smelled = Scent.OfFoodIn(pile) > 0.5;")]
    [InlineData("        bool smelled = Scent.OfCache(cache) > 0.5;")]
    [InlineData("        bool smelled = Carcasses.Scent(world, c) > 0.5;")]
    [InlineData("        double seen = 11 * SpeciesTable.Of(animal.Species).PerceptionFactor;")]
    [InlineData("        double seen = 11 / SpeciesTable.Of(other.Species).StealthFactor;")]
    public void NoticingRules_CatchASecondModel(string body)
    {
        string[] lines = ["    static bool Spots(World world, Agent animal, Agent threat)", "    {", body, "    }"];
        Assert.NotEmpty(Violations(NoticingRules, "Food.cs", lines));
        // Allowed in PreyNotices, combat's roll until the combat rebuild; not in another member of the same file.
        string[] fauna = ["    public static bool PreyNotices(World world, Agent predator, Agent prey)", "    {", "        stealth *= row.StealthFactor;", "    }",
                          "    static bool Other(World world)", "    {", "        stealth *= row.StealthFactor;", "    }"];
        Assert.Equal(["Fauna.cs:7 (Other) reads a target's stealth: stealth *= row.StealthFactor;"], Violations(NoticingRules, "Fauna.cs", fauna));
    }

    // ---- world events: every one names its tile, and every one can be filed ----

    static IReadOnlyList<Type> EventTypes() =>
        typeof(WorldEvent).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(WorldEvent)) && !t.IsAbstract).OrderBy(t => t.Name).ToList();

    /// Every WorldEvent has a Tile, so it can be filed in a tile journal (short-loop plan, Asks of
    /// the Rebuild). The base record demands one; this checks each event is given it, from a
    /// TileId or a PoolId of its own, never left to default.
    [Fact]
    public void EveryWorldEvent_IsGivenItsTile()
    {
        Assert.True(EventTypes().Count >= 30);
        var missing = EventTypes()
            .Where(t => !t.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(TileId) || p.ParameterType == typeof(PoolId))))
            .Select(t => t.Name).ToList();
        Assert.True(missing.Count == 0, "no tile given: " + string.Join(", ", missing));
    }

    /// Journals are saved: an event type with no JsonDerivedType line would throw the first time one is filed.
    [Fact]
    public void EveryWorldEvent_IsRegisteredForTheSave()
    {
        var registered = typeof(WorldEvent).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(a => a.DerivedType).ToHashSet();
        var missing = EventTypes().Where(t => !registered.Contains(t)).Select(t => t.Name).ToList();
        Assert.True(missing.Count == 0, "not registered: " + string.Join(", ", missing));
    }

    /// An activity is saved while an NPC or animal is part-way through one (Agent.Doing): a subtype with
    /// no JsonDerivedType line throws the first time someone is saved doing it.
    [Fact]
    public void EveryActivity_IsRegisteredForTheSave()
    {
        var registered = Save.Options.GetTypeInfo(typeof(Activity)).PolymorphismOptions!.DerivedTypes.Select(d => d.DerivedType).ToHashSet();
        var activities = typeof(Activity).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Activity)) && !t.IsAbstract).ToList();
        Assert.True(activities.Count >= 25);
        var missing = activities.Where(t => !registered.Contains(t)).Select(t => t.Name).OrderBy(n => n).ToList();
        Assert.True(missing.Count == 0, "not registered: " + string.Join(", ", missing));
    }

    /// In a busy run every event raised carries a real tile on the map: none left at its default.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ABusyRun_RaisesNoEventWithoutATile()
    {
        var events = Phase3GateTests.RunCollecting(200);
        var m = Map.Of(TestWorlds.New(17));
        Assert.True(events.Select(e => e.GetType()).Distinct().Count() >= 12, string.Join(", ", events.Select(e => e.GetType().Name).Distinct()));
        var bad = events.Where(e => e.Tile == default || !m.InBounds(e.Tile)).Select(e => e.ToString()).Take(5).ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    // ---- the save graph (plan: entities are referenced by id, never by object) ----

    /// Nothing in a saved world is reachable twice. An object shared by two owners (one Mind for
    /// two agents, one Gear in a pack and a fight) is one object in memory and two after a load,
    /// so the loaded world behaves differently from the saved one.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ABusyWorld_HasNoObjectReachableTwice()
    {
        // Its own live build, never Phase3GateTests.BusyDay: a save/load copy would split a shared object in two.
        var (world, _) = Phase3GateTests.Run(160);
        // The NPC is in it, caught with work in hand: its mind and its work session are walked too.
        var npc = world.Agents.Values.Single(a => TestKit.IsNpc(a));
        // Revived (as Play revives the player) and watered, so the save is walked with a living NPC whatever
        // the busy day made of it: on seed 17 a wolf pack lies up on its kill beside the NPC's camp.
        if (!Sim.IsAlive(npc)) npc.Members[0] = BodyState.BaselineHuman();
        npc.Body.HydrationMl = Body.MaxHydrationMl;
        TestKit.Give(Items.Pack(world, npc.Id), Resource.Water, 3);
        for (int i = 0; i < 3 * 24 * 60 && npc.Doing?.Work == null; i++)
        {
            Sim.Advance(world, 1);
            if (!Sim.IsAlive(npc)) npc.Members[0] = BodyState.BaselineHuman(); // the pack may come for it again (#84: bolder on its kill)
        }
        Assert.True(npc.Doing?.Work != null, $"no work in hand at minute {world.Minute}: {npc.Doing?.Activity} at {npc.Tile}, alive {Sim.IsAlive(npc)}");
        string json = JsonSerializer.Serialize(world, new JsonSerializerOptions(Save.Options) { ReferenceHandler = ReferenceHandler.Preserve });
        int at = json.IndexOf("\"$ref\"", StringComparison.Ordinal);
        Assert.True(at < 0, at < 0 ? "" : $"an object reachable twice: ...{json.Substring(Math.Max(0, at - 300), 400)}...");
    }

    /// Saved state names other entities by id: no saved property is typed World or Agent (or a
    /// collection of them), except World.Agents itself, where agents live.
    [Fact]
    public void SavedState_ReferencesNoEntityByObject()
    {
        static IEnumerable<Type> Parts(Type t) =>
            t.IsArray ? [t.GetElementType()!] : t.IsGenericType ? t.GetGenericArguments() : [];
        static bool Mentions(Type t, Type entity) => t == entity || Parts(t).Any(p => Mentions(p, entity));
        static IEnumerable<Type> Closure(Type t) => Parts(t).SelectMany(Closure).Prepend(t);

        var seen = new HashSet<Type>();
        var queue = new Queue<Type>([typeof(World)]);
        var violations = new List<string>();
        while (queue.TryDequeue(out var type))
        {
            if (!seen.Add(type) || type.Namespace != typeof(World).Namespace || type.IsEnum) continue;
            foreach (var derived in type.GetCustomAttributes<JsonDerivedTypeAttribute>()) queue.Enqueue(derived.DerivedType);
            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (prop.GetMethod?.IsPublic != true) continue;
                if (prop.GetCustomAttribute<JsonIgnoreAttribute>() is { Condition: JsonIgnoreCondition.Always }) continue;
                bool home = type == typeof(World) && prop.Name == nameof(World.Agents);
                if (!home && (Mentions(prop.PropertyType, typeof(World)) || Mentions(prop.PropertyType, typeof(Agent))))
                    violations.Add($"{type.Name}.{prop.Name} is {prop.PropertyType.Name}: name it by id");
                foreach (var part in Closure(prop.PropertyType)) queue.Enqueue(part);
            }
        }
        Assert.Contains(typeof(Carcass), seen); // the walk reached the tiles' contents
        Assert.Contains(typeof(Mind), seen); // and through the mind to its polymorphic memory
        Assert.Contains(typeof(NativeMemory), seen);
        Assert.Contains(typeof(Doing), seen); // and what an agent is doing, work in hand and all
        Assert.Contains(typeof(WorkSession), seen);
        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }
}
