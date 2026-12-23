using System.Text.Json;
namespace Survival.Web;

/// Development only: drives a game into a state that is slow or chancy to reach by play, so the
/// page can be screenshotted there and tests can check the view. Not part
/// of the boundary a player's client uses; the page calls it only for ?scenario=.
public static class Scenarios
{
    public static readonly IReadOnlyList<string> Names = ["supplied", "fight", "dead", "won", "winter", "trails", "bleeding", "wounds", "frostbite", "fall", "nauseous", "teas", "sore", "cough", "cuts", "wet", "carcass", "frozen", "dusk", "nightfire", "freezing", "torchlight", "warming", "lowfire", "buried", "frozenin", "occupied", "dead-body", "unfinished", "fed", "sheet", "remains", "found", "used", "used-winter", "opinion", "asked", "cold", "spent", "deprived", "working", "prowler", "body", "den", "melted", "lonely", "rack", "cache"];

    /// Prints laid for a scenario lie this near the player, where a few animals' fresh prints are noticed.
    const double PrintsNoticedTiles = 2;

    static bool Near(TileId t, TileId c) => Math.Sqrt((t.X - c.X) * (t.X - c.X) + (t.Y - c.Y) * (t.Y - c.Y)) <= PrintsNoticedTiles;

    /// The cold scenario's core: shivering hard and mildly hypothermic.
    const double ColdScenarioCoreF = 93.5;
    /// The spent scenario's sleep debt, as a share of the way from tired to fully spent: under where collapse begins.
    const double SpentScenarioPctOfRamp = 0.55;
    /// An empty water store is lethal thirst, so the deprived scenario leaves this much of it.
    const double DeprivedScenarioWaterPct = 0.01;
    /// The wounds scenario's blows: a minor cut and a severe one.
    const double ShallowCut = 0.4, DeepCut = 1.3;
    /// The lonely scenario's company: halfway between its Need and Want lines.
    const double LonelyScenarioCompanyPct = (Priorities.CompanyNeedPct + Priorities.CompanyWantPct) / 2;
    /// The lowfire scenario's burning sticks: a few minutes of flame.
    const double LowFireKg = 0.15;

    /// Draws the found scenario tries for a wolf's kill; how often one comes up is FoundCarcasses.Lay's cause draw.
    const int FoundScenarioMaxDraws = 50;

    /// 15 January, 09:00, counted from the clock's start.
    static readonly long WinterMinute = Weather.MinuteOn(15);

    /// A new game's clock moved on to mid-January before anything has happened. Ground catches a tile up
    /// from the sky alone, so the ground has lived the autumn and winter.
    static void ToWinter(World w)
    {
        if (w.Minute != 0) throw new InvalidOperationException($"Winter moves a new game's clock, not one at minute {w.Minute}");
        w.Minute = WinterMinute;
    }

    /// The nearest open tile east or west of this one.
    static TileId OpenBeside(World w, TileId c, string scenario)
    {
        var m = Map.Of(w);
        return Enumerable.Range(1, 4).SelectMany(r => new TileId[] { new(c.X + r, c.Y), new(c.X - r, c.Y) })
            .Cast<TileId?>().FirstOrDefault(t => m.InBounds(t!.Value) && m.TerrainAt(t.Value).IsPassable())
            ?? throw new InvalidOperationException($"The {scenario} scenario needs open ground beside camp; seed {w.Seed} has none");
    }

    public static string Apply(GameHost host, string name)
    {
        var w = host.World;
        var p = w.Agent(AgentId.Player);
        switch (name)
        {
            // Wood, stone and fibre in the pack: enough to make a staff and a knife.
            case "supplied":
                {
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddPiece(pack, Resource.BirchBranch, 3);
                    Items.AddPieces(pack, Resource.Stone, [0.3, 0.3, 0.3]);
                    Items.AddKg(pack, Resource.PlantFiber, 0.3);
                    Items.AddKg(pack, Resource.BirchBark, 0.1);
                    break;
                }
            // A lone wolf on the player's tile, stalked: the player's hunt opens on the grid.
            case "fight":
                {
                    var wolf = Agents.Spawn(w, Species.Wolf, p.Tile);
                    Fauna.BeginHunt(w, AgentId.Player, wolf);
                    break;
                }
            // Bled out from a wolf's deep cut to the left leg: the blood already near the line, the wolf gone.
            case "dead":
                {
                    var wolf = new Cause(new AgentId(int.MaxValue), "a wolf");
                    Body.Damage(p.Body, new DamageInfo(2.0, DamageType.Sharp, BodyTarget.LeftLeg, wolf), w.Rng("scenario", AgentId.Player));
                    p.Body.WoundedBy = wolf; // as a fight's blow leaves it
                    p.Body.BloodPct = 0.55;
                    for (int i = 0; i < 120 && Body.IsAlive(p.Body); i++) Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // Two bleeding cuts, a moss bandage and a handful of sphagnum: the remedies on offer.
            case "bleeding":
                {
                    var rng = w.Rng("scenario", AgentId.Player);
                    Body.Damage(p.Body, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.LeftArm), rng);
                    Body.Damage(p.Body, new DamageInfo(0.6, DamageType.Sharp, BodyTarget.RightLeg), rng);
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddPiece(pack, Resource.MossBandage, 0.25);
                    Items.AddKg(pack, Resource.SphagnumMoss, 0.05);
                    break;
                }
            // A shallow cut and a deep one: the Injuries panel's rows at two severities.
            case "wounds":
                {
                    var rng = w.Rng("scenario", AgentId.Player);
                    Body.Damage(p.Body, new DamageInfo(ShallowCut, DamageType.Sharp, BodyTarget.LeftArm), rng);
                    Body.Damage(p.Body, new DamageInfo(DeepCut, DamageType.Sharp, BodyTarget.RightLeg), rng);
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // A step from the end of a crossing east whose fall is certain: the next walk east lands an injury.
            case "fall":
                {
                    if (Traversal.Blocked(w, p, p.Tile, Map.Step(p.Tile, Direction.East)) is { } blocked)
                        throw new InvalidOperationException($"fall: the walk east is blocked: {blocked}");
                    p.Crossing = new Crossing { From = p.Tile, Dir = Direction.East, Covered = Crossing.Whole - 1, RiskPct = 1 };
                    break;
                }
            // Mid-January, after two hours bare-handed and barefoot in a felt -30F wind, the body kept warm. The two hours
            // pass on the clock's one minute, which is the frostbite's Dealt.
            case "frostbite":
                {
                    ToWinter(w);
                    var cold = new SurvivalContext { AirTempF = -30, WindLevel = 0.5, ClothingClo = 4, ActivityFactor = 1.0 };
                    for (int i = 0; i < 120; i++)
                    {
                        p.Body.CoreTempF = Body.BaseCoreTempF;
                        Body.Tick(w, p, cold, []);
                    }
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // Sick from a bad meal, with meat nearly fresh and well spoiled in the pack and juniper to chew.
            case "nauseous":
                {
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddPiece(pack, Resource.RawMeat, 0.4, ItemEffects.SpoilingAt(0.05));
                    Items.AddPiece(pack, Resource.RawMeat, 0.5, ItemEffects.SpoilingAt(0.6));
                    Items.AddKg(pack, Resource.JuniperBerry, 0.04);
                    Effects.Set(p.Body, EffectKind.Nauseous, 0.7);
                    break;
                }
            // Tinder, sticks and a hide come in out of the rain at different wetness: the pack says how wet.
            case "wet":
                {
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddKg(pack, Resource.Tinder, 0.05, [new(EffectKind.Wet, 0.6, false)]);
                    Items.AddPiece(pack, Resource.Stick, 0.3, [new(EffectKind.Wet, 0.15, false)]);
                    Items.AddPiece(pack, Resource.Stick, 0.4, [new(EffectKind.Wet, 0.7, false)]);
                    Items.AddPiece(pack, Resource.Hide, 1.5, [new(EffectKind.Wet, 0.4, false)]);
                    break;
                }
            // Berries and water in the pack: Eat says what a portion gives, Drink where the water comes from.
            case "fed":
                {
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddKg(pack, Resource.Berries, 0.5);
                    Items.AddKg(pack, Resource.Water, 1.5);
                    break;
                }
            // Three cuts of meat, fresh, middling and well spoiled: the pack offers each to eat or move.
            case "cuts":
                {
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddPiece(pack, Resource.RawMeat, 0.3, ItemEffects.SpoilingAt(0.05));
                    Items.AddPiece(pack, Resource.RawMeat, 0.4, ItemEffects.SpoilingAt(0.3));
                    Items.AddPiece(pack, Resource.RawMeat, 0.5, ItemEffects.SpoilingAt(0.6));
                    break;
                }
            // In pain and feverish, with a cup of each tea and willow bark to chew.
            case "teas":
                {
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddPiece(pack, Resource.WillowBarkTea, 0.36);
                    Items.AddPiece(pack, Resource.ChagaTea, 0.4);
                    Items.AddKg(pack, Resource.WillowBark, 0.06);
                    Effects.Set(p.Body, EffectKind.Pain, 0.6);
                    Effects.Set(p.Body, EffectKind.Fever, 0.5);
                    break;
                }
            // Sore from days of chopping and stiff from a night on bare ground.
            case "sore":
                Effects.Set(p.Body, EffectKind.Sore, 0.4);
                Effects.Set(p.Body, EffectKind.Stiff, 0.5);
                break;
            // Company under its Want line, where loneliness starts to cost sleep.
            case "lonely":
                p.Body.CompanyPct = LonelyScenarioCompanyPct;
                break;
            case "cough":
                {
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddPiece(pack, Resource.PineNeedleTea, 0.36);
                    Items.AddKg(pack, Resource.PineNeedles, 0.06);
                    Effects.Set(p.Body, EffectKind.Cough, 0.5);
                    break;
                }
            // A person dead of the cold on the player's tile, their kit still on them: Bury is on offer.
            case "dead-body":
                {
                    var dead = w.Agent(Npc.Spawn(w, p.Tile));
                    dead.Body.BloodPct = 0;
                    Body.MarkDead(dead.Body, w.Minute, Body.TheCold);
                    break;
                }
            // A hare dead eight hours at a thaw on the player's tile: its line says how spoiled it is.
            case "carcass":
                {
                    var hare = Carcasses.Create(w, p.Tile, "Hare", BodyState.Create(BodyKind.Quadruped, 2.06, 0.1, 0.5), w.Minute);
                    hare.EffectiveHours = 8;
                    hare.Effects = ItemEffects.SpoilingAt(0.35);
                    break;
                }
            // A person dead of the cold on the player's tile, a spear in their pack and a hide on their chest: searched, not eaten.
            case "body":
                {
                    var dead = w.Agent(Npc.Spawn(w, p.Tile));
                    Items.PackOf(dead)!.Gear.Add(Items.Make("wooden_spear"));
                    dead.Body.Worn.Add(Items.Make("bear_hide_chest"));
                    dead.Body.BloodPct = 0;
                    Body.MarkDead(dead.Body, w.Minute, Body.TheCold);
                    break;
                }
            // A person dead of the cold on the player's tile with only a half-made club, and no one else about to put anything
            // down: searched, the pile holds only that.
            case "unfinished":
                {
                    foreach (var other in w.Agents.Values.Where(a => Remains.IsPerson(a) && a.Id != p.Id).Select(a => a.Id).ToList()) Agents.Remove(w, other);
                    var dead = w.Agent(Npc.Spawn(w, p.Tile));
                    var pack = Items.PackOf(dead)!;
                    Items.TakeEverything(pack);
                    pack.Projects = [new MakeProject { Recipe = "stone_club", MinutesDone = 5 }];
                    dead.Body.Worn.Clear();
                    dead.Body.BloodPct = 0;
                    Body.MarkDead(dead.Body, w.Minute, Body.TheCold);
                    break;
                }
            // Mid-January: a hare part frozen on the player's tile, and two cuts carried, one frozen through.
            case "frozen":
                {
                    ToWinter(w);
                    var hare = Carcasses.Create(w, p.Tile, "Hare", BodyState.Create(BodyKind.Quadruped, 2.06, 0.1, 0.5), w.Minute);
                    hare.Effects = [new(EffectKind.Spoiling, 0.1, false), new(EffectKind.Frozen, 0.6, false)];
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddPiece(pack, Resource.RawMeat, 0.4, [new(EffectKind.Frozen, 1, false)]);
                    Items.AddPiece(pack, Resource.RawMeat, 0.3, [new(EffectKind.Spoiling, 0.05, false), new(EffectKind.Frozen, 0.3, false)]);
                    break;
                }
            case "won":
                p.Tile = Map.Of(w).Exit;
                break;
            // Mid-January, and the player takes a look at the ground.
            case "winter":
                {
                    ToWinter(w);
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // Mid-January on a found hidden stock under deeper snow than it stands: buried, with digging out its action.
            case "buried":
                {
                    ToWinter(w);
                    var camp = Map.Of(w).Camp;
                    var found = Enumerable.Range(1, 40).SelectMany(r => Enumerable.Range(-r, 2 * r + 1)
                            .SelectMany(dx => new[] { new TileId(camp.X + dx, camp.Y + r - Math.Abs(dx)), new TileId(camp.X + dx, camp.Y - r + Math.Abs(dx)) }))
                        .Where(t => Map.Of(w).InBounds(t))
                        .SelectMany(t => Pools.At(w, t).Select((def, i) => (Tile: t, Index: i, Def: def)))
                        .FirstOrDefault(x => x.Def is StockPool { RevealAtHours: > 0 } s && Ground.SnowOverPlacementsM(w, x.Tile) >= s.PlacementHeightM);
                    if (found.Def == null) throw new InvalidOperationException($"The buried scenario needs a hidden stock under the snow near camp; seed {w.Seed} has none");
                    Memory.Of(p).Discovered.Add(new PoolId(found.Tile, found.Index));
                    p.Tile = found.Tile;
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // Mid-January, a caribou dead a day beside the player, frozen through and to the ground: breaking it free is
            // its action, refused for want of a stone or a blade.
            case "frozenin":
                {
                    ToWinter(w);
                    var caribou = Carcasses.Create(w, p.Tile, "Caribou", BodyState.Create(BodyKind.Quadruped, 124, 0.15, 0.6), w.Minute - 24 * 60);
                    Carcasses.FreezeThrough(caribou);
                    Items.Pack(w, AgentId.Player).Gear.RemoveAll(g => Items.Def(g).Capabilities.Any(c => (c & Conditions.FreesIt) != 0));
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // A caribou carcass on the player's tile with a fed wolf pack attending it: "occupied", its verbs refused.
            case "occupied":
                {
                    Carcasses.Create(w, p.Tile, "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("scenario")), w.Minute);
                    foreach (var id in Agents.SpawnGroup(w, Species.Wolf, p.Tile, 3))
                        foreach (var b in w.Agent(id).Members) b.CaloriesKcal = Body.CaloriesCapacityKcal(b);
                    break;
                }
            // Mid-January, the core down to 93.5F: shivering hard and going hypothermic, the map closing in blue.
            case "cold":
                {
                    ToWinter(w);
                    p.Body.CoreTempF = ColdScenarioCoreF;
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // Awake well past tiredness, just short of where a body starts to drop where it stands: the map's edges darken.
            case "spent":
                {
                    var human = SpeciesTable.Of(Species.Human);
                    p.Body.SleepDebtMinutes = SleepDebt.OnsetMinutes(human) + SpentScenarioPctOfRamp * (SleepDebt.FullMinutes(human) - SleepDebt.OnsetMinutes(human));
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // No food in the stomach and the water store almost gone, nothing else wrong: Hungry and Thirsty near full.
            case "deprived":
                {
                    p.Body.CaloriesKcal = 0;
                    p.Body.HydrationMl = DeprivedScenarioWaterPct * Body.MaxHydrationMlOf(p.Body);
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // A winter evening, the light going: 16:30 on 15 January.
            case "dusk":
                {
                    ToWinter(w);
                    w.Minute += 7 * 60 + 29;
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // A winter night beside a fire burning on the player's tile: dark sky, light to work by.
            case "nightfire":
                {
                    ToWinter(w);
                    w.Minute += 10 * 60;
                    w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = p.Tile, BurningKg = { [Resource.BirchBranch] = 0.5 }, UnburnedKg = { [Resource.OakBranch] = 1.5 } };
                    Items.AddPieces(Items.Pack(w, AgentId.Player), Resource.Stone, [0.3]);
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // The nightfire's winter night with no fire: the body losing heat by the hour.
            case "freezing":
                {
                    ToWinter(w);
                    w.Minute += 10 * 60;
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // The freezing's night with no fire, the player holding a lit torch.
            case "torchlight":
                {
                    Apply(host, "freezing");
                    w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = p.Tile, CarriedBy = p.Id, TorchMinutesLeft = 240 };
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // The nightfire, come to cold: the core where the cold scenario leaves it, warming back by the flames.
            case "warming":
                {
                    Apply(host, "nightfire");
                    p.Body.CoreTempF = ColdScenarioCoreF;
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // A fire on the player's tile with minutes left in it and nothing unburned: the panel's countdown pulses red.
            case "lowfire":
                {
                    w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = p.Tile, BurningKg = { [Resource.Stick] = LowFireKg } };
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // The night's fire with the water melted from snow waiting at it: what most nights leave there.
            case "melted":
                {
                    Apply(host, "nightfire");
                    var water = new Inventory();
                    Items.Add(water, Resource.Water, 4);
                    w.Stations[Fire.PitAt(w, p.Tile)!.Value] = new StationState { Ready = water };
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // Around camp, one of each mark the map draws, each stood on and taken in, the player back at camp: a cold
            // pit and a rack, a carcass with meat beside bones, a dead person, a grave, a cache beside a pile, a hidden stock
            // discovered, and bones far off, seen and walked away from, drawn dimmed as last seen.
            case "remains":
                {
                    var m = Map.Of(w);
                    var c = p.Tile;
                    int side = c.X < m.Width / 2 ? 1 : -1;
                    TileId At(int dx, int dy) => new(c.X + side * dx, c.Y + dy);
                    TileId Open(int dx, int dy) => Enumerable.Range(0, 6).Select(k => At(dx + k, dy)).Cast<TileId?>()
                        .FirstOrDefault(t => m.InBounds(t!.Value) && m.TerrainAt(t.Value).IsPassable() && t != c)
                        ?? throw new InvalidOperationException($"The remains scenario needs open ground east of {At(dx, dy)}; seed {w.Seed} has none");
                    Carcass Lay(TileId t, Species animal) => Carcasses.Create(w, t, animal.ToString(), SpeciesTable.Average(animal), w.Minute);
                    var pitTile = Open(1, 0);
                    w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = pitTile };
                    w.Racks[new RackId(w.NextRackId++)] = new RackState { Tile = pitTile };
                    var kill = Open(1, 2);
                    var bitten = SpeciesTable.Average(Species.Caribou); // a wolf's kill, a fox at it since
                    Body.Damage(bitten, new DamageInfo(1, DamageType.Pierce, Maker: new WoundMaker(Species.Wolf)), w.Rng("scenario"));
                    Carcasses.Create(w, kill, nameof(Species.Caribou), bitten, w.Minute).EatenBy = [Species.Wolf, Species.Fox];
                    Lay(kill, Species.Caribou).EffectiveHours = Remains.GoneHours / 2;
                    var dead = w.Agent(Npc.Spawn(w, Open(1, -2)));
                    dead.Body.BloodPct = 0;
                    Body.MarkDead(dead.Body, w.Minute, Body.TheCold);
                    var buried = w.Agent(Npc.Spawn(w, Open(3, -2)));
                    Body.MarkDead(buried.Body, w.Minute, Body.TheCold);
                    Remains.Bury(w, LocationFeatures.OfAgent(w, buried.Id), AgentId.Player);
                    var store = Open(3, 0);
                    Caches.Place(w, store, CacheKind.RockCleft);
                    Items.AddPieces(Items.PileAt(w, store), Resource.Stone, [0.3]);
                    var far = Open(Sight.MaxTiles + 2, 0);
                    Lay(far, Species.Caribou).EffectiveHours = Remains.GoneHours / 2;
                    var memory = Memory.Of(p);
                    var discovery = Enumerable.Range(2, 12).SelectMany(r => new[] { At(0, r), At(0, -r), At(-r, 0) })
                        .Where(t => m.InBounds(t))
                        .SelectMany(t => Pools.At(w, t).Select((def, i) => (Id: new PoolId(t, i), Def: def)))
                        .FirstOrDefault(x => x.Def is StockPool { RevealAtHours: > 0 });
                    if (discovery.Def == null) throw new InvalidOperationException($"The remains scenario needs a hidden stock near camp; seed {w.Seed} has none");
                    foreach (var look in new[] { far, pitTile, kill, dead.Tile, buried.Tile, store })
                    {
                        (p.Tile, p.Crossing) = (look, null);
                        Sim.Step(w, new Wait(AgentId.Player), 1);
                    }
                    memory.Discovered.Add(discovery.Id);
                    memory.Places.TryAdd(discovery.Id.Tile, new TileMemory { SeenMinute = w.Minute });
                    (p.Tile, p.Crossing) = (c, null);
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // A discovery's frozen hare, laid where wolves range and dead of a wolf: the first draw that comes out a wolf's
            // kill, on an open tile beside camp, the wolves gone again and the player stood on it.
            case "found":
                {
                    var tile = OpenBeside(w, p.Tile, name);
                    var wolves = Agents.SpawnGroup(w, Species.Wolf, tile, 2);
                    for (int draw = 0; ; draw++)
                    {
                        if (draw == FoundScenarioMaxDraws) throw new InvalidOperationException($"The found scenario drew no wolf's kill; seed {w.Seed}");
                        var c = FoundCarcasses.Lay(w, tile, Species.Hare, 0.5, $"scenario found {draw}");
                        if (c.EatenBy is [Species.Wolf]) { Carcasses.FreezeThrough(c); break; }
                        w.Tiles[tile].Carcasses!.Remove(c);
                    }
                    foreach (var wolf in wolves) w.Agents.Remove(wolf);
                    (p.Tile, p.Crossing) = (tile, null);
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // The Deadfall Maze's den found, the player stood at it with a lit torch: both ways to raid it on offer.
            case "den":
                {
                    var m = Map.Of(w);
                    var den = Enumerable.Range(0, m.Width * m.Height).Select(i => new TileId(i % m.Width, i / m.Width))
                        .SelectMany(t => Pools.At(w, t).Select((def, i) => (Id: new PoolId(t, i), Def: def)))
                        .FirstOrDefault(x => x.Def is SmallGameDen);
                    if (den.Def == null) throw new InvalidOperationException($"The den scenario needs a Deadfall Maze; seed {w.Seed} has none");
                    (p.Tile, p.Crossing) = (den.Id.Tile, null);
                    Memory.Of(p).Discovered.Add(den.Id);
                    w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = p.Tile, CarriedBy = p.Id, TorchMinutesLeft = 240 };
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // Off camp, by a curing rack with raw meat to put on it or by a cache with food in it, a pile of two things beside.
            case "rack":
            case "cache":
                {
                    var tile = OpenBeside(w, p.Tile, name);
                    if (name == "rack")
                    {
                        w.Racks[new RackId(w.NextRackId++)] = new RackState { Tile = tile };
                        Items.AddPiece(Items.Pack(w, AgentId.Player), Resource.RawMeat, 0.5);
                    }
                    else Items.AddPiece(w.Caches[Caches.Place(w, tile, CacheKind.RockCleft)].Contents, Resource.DriedMeat, 0.5);
                    Items.AddPieces(Items.PileAt(w, tile), Resource.Stone, [0.3, 0.3]);
                    Items.AddPiece(Items.PileAt(w, tile), Resource.BirchBranch, 1);
                    (p.Tile, p.Crossing) = (tile, null);
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // Used ground on forest, plain, marsh and hills; used-winter: the same in mid-January's snow.
            case "used":
            case "used-winter":
                if (name == "used-winter") ToWinter(w);
                UsedGround(w, p);
                break;
            // Winter, with routes trodden near camp and prints fresh around the player. The trodden amount is
            // written as it stands, a little over each tier so it holds through the looks, not walked in: the
            // scenario does not hang on how fast feet pack a route.
            case "trails":
                {
                    ToWinter(w);
                    var m = Map.Of(w);
                    var c = p.Tile;
                    int side = c.X < m.Width / 2 ? 1 : -1; // toward the open side of the map
                    TileId At(int dx, int dy) => new(c.X + side * dx, c.Y + dy);
                    bool Open(TileId t) => m.InBounds(t) && m.TerrainAt(t).IsPassable();
                    void Tread(TileId a, TileId b, double trodden)
                    {
                        if (Open(a) && Open(b)) w.Trails[new EdgeId(a, b)] = new EdgeTrodden(trodden, w.Minute);
                    }
                    // A route out of camp: a trail beside it, a path further on, a trace where it turns north.
                    for (int i = 0; i < 8; i++) Tread(At(i, 1), At(i + 1, 1), i < 3 ? Tracks.TrailAt + 0.1 : i < 5 ? Tracks.PathAt + 0.1 : Tracks.TraceAt + 0.1);
                    for (int j = 1; j > -4; j--) Tread(At(8, j), At(8, j - 1), Tracks.TraceAt + 0.1);
                    // Grazing ground beyond it, trodden on every side.
                    for (int y = -8; y <= -5; y++)
                        for (int x = 5; x <= 9; x++)
                        {
                            Tread(At(x, y), At(x + 1, y), Tracks.TrailAt + 0.1);
                            Tread(At(x, y), At(x, y + 1), Tracks.TrailAt + 0.1);
                        }
                    // The player has walked out along it and looked, and is back in camp.
                    foreach (var look in new[] { At(4, 1), At(8, 0), At(8, -4), At(7, -7) })
                    {
                        if (!Open(look)) continue;
                        (p.Tile, p.Crossing) = (look, null);
                        Sim.Step(w, new Wait(AgentId.Player), 1);
                    }
                    (p.Tile, p.Crossing) = (c, null);
                    // Prints on the nearest ground in sight, never water, and open ground first, since forest
                    // shows them only between the trees: a person heading east, a wolf pack heading north,
                    // caribou crossing every way.
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    var open = Sight.InView(w, p)
                        .Where(t => t != c && Near(t, c)
                            && m.TerrainAt(t).IsPassable() && m.TerrainAt(t) is not (Terrain.Water or Terrain.DeepWater))
                        .OrderBy(t => m.TerrainAt(t) == Terrain.Forest).ThenBy(t => Math.Abs(t.X - c.X) + Math.Abs(t.Y - c.Y)).ThenBy(t => t)
                        .Take(3).ToList();
                    if (open.Count < 3) throw new InvalidOperationException($"The trails scenario needs three tiles of ground in sight near camp; seed {w.Seed} has {open.Count}");
                    // One walker a crossing: a person and a hare, four wolves, three caribou each way.
                    Tracks.RecordMove(w, Map.Step(open[0], Direction.West), open[0], Species.Human);
                    Tracks.RecordMove(w, Map.Step(open[0], Direction.South), open[0], Species.Hare);
                    for (int i = 0; i < 4; i++) Tracks.RecordMove(w, Map.Step(open[1], Direction.South), open[1], Species.Wolf);
                    foreach (var dir in new[] { Direction.West, Direction.East, Direction.North, Direction.South })
                        for (int i = 0; i < 3; i++) Tracks.RecordMove(w, Map.Step(open[2], dir), open[2], Species.Caribou);
                    Memories.Glance(w, p); // the player looks about and notices them
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // Mid-January, for the tile sheet: an old camp two tiles off with a cold fire pit, a lean-to and a caribou
            // dead six hours, which the player has stood on; four wolves' prints and a caribou herd in sight; the player back
            // at their own camp, in the winter's snow.
            case "sheet":
                {
                    ToWinter(w);
                    var m = Map.Of(w);
                    var c = p.Tile;
                    int Steps(TileId t) => Math.Abs(t.X - c.X) + Math.Abs(t.Y - c.Y);
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    var open = Sight.InView(w, p)
                        .Where(t => t != c && m.TerrainAt(t).IsPassable() && m.TerrainAt(t) is not (Terrain.Water or Terrain.DeepWater)
                            && m.SiteAt(t) == null && m.CaveAt(t) == Cave.None && Shelters.At(w, t) == null && Fire.PitAt(w, t) == null)
                        .OrderBy(t => Steps(t)).ThenBy(t => t).ToList();
                    var camp = open.FirstOrDefault(t => Steps(t) == 2);
                    var prints = open.FirstOrDefault(t => t != camp && Near(t, c));
                    var herd = open.LastOrDefault(t => t != camp && t != prints);
                    if (camp == default || prints == default || herd == default)
                        throw new InvalidOperationException($"The sheet scenario needs three tiles of open ground in sight near camp; seed {w.Seed} has {open.Count}");
                    w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = camp };
                    Shelters.Place(w, camp, new ShelterDef("Lean-to", ShelterKind.LeanTo));
                    Carcasses.Create(w, camp, "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("scenario")), w.Minute - 6 * 60);
                    (p.Tile, p.Crossing) = (camp, null);
                    // A snare set there, known as set: the sheet and the map show it as last checked.
                    Items.Pack(w, AgentId.Player).Gear.Add(Items.Make("simple_snare"));
                    Sim.Step(w, new SetSnare(AgentId.Player, "simple_snare"), Snares.SetMinutes);
                    Sim.Step(w, new Wait(AgentId.Player), 1); // stood on it: everything there is remembered
                    if (Sim.Refusal(w, new HuntSmallGame(AgentId.Player)) is { } refused)
                        throw new InvalidOperationException($"The sheet scenario hunts small game at the old camp; seed {w.Seed} refuses it: {refused.Reason}");
                    Sim.Step(w, new HuntSmallGame(AgentId.Player), 1); // and its small game, hunted
                    (p.Tile, p.Crossing) = (c, null);
                    for (int i = 0; i < 4; i++) Tracks.RecordMove(w, Map.Step(prints, Direction.South), prints, Species.Wolf);
                    Agents.SpawnGroup(w, Species.Caribou, herd, 6);
                    Memories.Glance(w, p); // the player looks about and notices the prints
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // A sated wolf pack in the open a few tiles off, not yet seen: the next minutes' glance sees it come
            // into sight and stops whatever the player is doing, the page's idle clock included.
            case "prowler":
                {
                    var m = Map.Of(w);
                    var at = Enumerable.Range(2, 3).SelectMany(d => new[] { new TileId(p.Tile.X + d, p.Tile.Y), new TileId(p.Tile.X - d, p.Tile.Y), new TileId(p.Tile.X, p.Tile.Y + d), new TileId(p.Tile.X, p.Tile.Y - d) })
                        .Where(t => m.InBounds(t) && m.TerrainAt(t).IsPassable()).Cast<TileId?>().FirstOrDefault()
                        ?? throw new InvalidOperationException($"The prowler scenario finds no open tile near the player on seed {w.Seed}");
                    foreach (var wolf in Agents.SpawnGroup(w, Species.Wolf, at, 3))
                        foreach (var b in w.Agent(wolf).Members) b.CaloriesKcal = Body.CaloriesCapacityKcal(b); // fed: it watches, it does not hunt
                    break;
                }
            // A snare set at camp has taken a hare, and a bear has broken it taking the hare, #915; the player has
            // checked it: the tile sheet names the bear.
            case "snare-broken":
                {
                    if (SmallGame.GroundAt(w, p.Tile) == null)
                        throw new InvalidOperationException($"The snare-broken scenario sets a snare at camp; seed {w.Seed} has no small game there");
                    Items.Pack(w, AgentId.Player).Gear.Add(Items.Make("simple_snare"));
                    Sim.Step(w, new SetSnare(AgentId.Player, "simple_snare"), Snares.SetMinutes);
                    var id = Snares.At(w, p.Tile).Single();
                    var hare = Carcasses.Create(w, p.Tile, nameof(Species.Hare), SpeciesTable.NewBody(Species.Hare, w.Rng("scenario")), w.Minute);
                    w.Snares[id].Held = hare.Id;
                    w.Snares[id].BrokenBy = Species.Bear;
                    Sim.Step(w, new CheckSnare(AgentId.Player, id), Snares.CheckMinutes);
                    break;
                }
            // The companion beside the player at camp has seen them lay a stick in a cold pit there and, a minute on, put one on
            // the pile: her opinion of them and its two causes on the camp's sheet. Both while she is still at camp,
            // since an hour on her foraging may have taken her elsewhere.
            case "opinion":
                {
                    var pack = Items.Pack(w, AgentId.Player);
                    Items.AddPieces(pack, Resource.Stick, [0.5, 0.5]);
                    w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = p.Tile }; // a cold pit at camp
                    foreach (var act in new Activity[] { new AddFuel(AgentId.Player, Resource.Stick, 0.5), new PutDown(AgentId.Player, Resource.Stick, 0.5) })
                    {
                        if (Sim.Refusal(w, act) is { } refused) throw new InvalidOperationException($"The opinion scenario's {act} is refused on seed {w.Seed}: {refused.Reason}");
                        Sim.Step(w, act, 1);
                    }
                    Sim.Step(w, new Wait(AgentId.Player), 1);
                    break;
                }
            // The companion, thirsty with no water to hand, asks the player, who carries some: the line and "Give <name> water".
            case "asked":
                {
                    var person = w.Agents.Values.First(a => a.Mind is { FromInput: false } && Fauna.HasHands(a) && a.Tile == p.Tile);
                    if (w.Tiles.GetValueOrDefault(p.Tile)?.Pile is { } pile) pile.Amounts.Remove(Resource.Water);
                    person.Mind.Pack.Amounts.Remove(Resource.Water);
                    person.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
                    Items.Add(Items.Pack(w, AgentId.Player), Resource.Water, 2);
                    // A minute's wait through the host, so the ask is in the page's log.
                    var view = JsonSerializer.Deserialize(host.View(), HostJson.Default.ViewDto)!;
                    host.Act($$"""{"verb":"{{view.Tile.Single(v => v.Label == "Wait").Id}}"}""");
                    host.Act("""{"advance":1}""");
                    host.Act("""{"stop":true}""");
                    if (Proposals.OpenAsk(w, person) == null)
                        throw new InvalidOperationException($"The asked scenario's companion does not ask on seed {w.Seed}");
                    break;
                }
            // The companion a tile west of camp, walking back with firewood for the fire: the map's hover and her sheet
            // read her plan and her step, "Walking east for warmth".
            case "working":
                {
                    var her = w.Agents.Values.First(a => a.Mind is { FromInput: false } && Fauna.HasHands(a));
                    var camp = p.Tile;
                    her.Tile = Map.Step(camp, Direction.West);
                    Items.AddPieces(Items.PackOf(her)!, Resource.PineFirewood, [2.4, 2.6]);
                    her.Mind.Plan = new Plan(Goal.Warmth, Priority.Want, w.Minute, 600);
                    her.Mind.Steps = [new PlanStep(StepVerb.Fire, camp)];
                    var home = new Travel(her.Id, Direction.East);
                    Traversal.Begin(w, home);
                    her.Doing = new Doing { Plain = home, MinutesLeft = 30 };
                    break;
                }
            default:
                throw new ArgumentException($"No scenario '{name}'; there are {string.Join(", ", Names)}");
        }
        return host.View();
    }

    /// The player at the nearest place to camp with forest, plain, marsh and hills close by: on each terrain's nearest
    /// tiles in sight, worked ground, then grazed, felled, picked, felled with worked, and all four, each where the tile
    /// has the ground for it. Written as the pools' own
    /// state, then stood on and read, the player back at that place.
    static void UsedGround(World w, Agent p)
    {
        var m = Map.Of(w);
        var memory = Memory.Of(p);
        var rng = w.Rng("scenario");
        Terrain[] terrains = [Terrain.Forest, Terrain.Plain, Terrain.Marsh, Terrain.Hills];
        SignKind[][] columns = [[SignKind.WorkedGround], [SignKind.Grazed], [SignKind.Felled], [SignKind.Picked], [SignKind.Felled, SignKind.WorkedGround],
            [SignKind.WorkedGround, SignKind.Grazed, SignKind.Felled, SignKind.Picked]];
        PoolId? PoolFor(TileId t, SignKind kind) => Pools.At(w, t).Select((def, i) => new PoolId(t, i)).Cast<PoolId?>()
            .FirstOrDefault(id => (kind, Pools.Def(w, id!.Value)) switch
            {
                (SignKind.WorkedGround or SignKind.Grazed, ForagePool) => true,
                (SignKind.Felled, TreePool) => Pools.HasTrees(w, id.Value),
                (SignKind.Picked, StockPool) => Pools.HasStock(w, id.Value),
                _ => false,
            });
        void Use(TileId t, SignKind kind)
        {
            var id = PoolFor(t, kind)!.Value;
            switch (Pools.Def(w, id))
            {
                case ForagePool when kind == SignKind.WorkedGround:
                    (Pools.ForageStateFor(w, id).HoursForaged, Pools.ForageStateFor(w, id).LastForagedMinute) = (2, w.Minute);
                    break;
                case ForagePool f:
                    foreach (var item in f.Items) Pools.SetGrazed(w, id, item.Resource, 0.9);
                    break;
                case TreePool:
                    for (int down = 0; down < Signs.StumpsToClearAnUncountedStand && Pools.HasTrees(w, id);)
                        if (Pools.Chop(w, id, 1e4, rng).CameDown) down++;
                    break;
                case StockPool stock:
                    memory.Discovered.Add(id);
                    Pools.WorkStock(w, id, stock.MinutesPerUnit * Math.Ceiling(stock.Items.Max(i => i.Units) * 0.8), new Inventory { Gear = [Items.Make("waterskin")] });
                    break;
            }
        }
        // Each terrain within two tiles, with a stock to pick from on it; the forest with trees to fell.
        bool AllNear(TileId t) => terrains.All(terrain => Enumerable.Range(-2, 5).SelectMany(dy => Enumerable.Range(-2, 5).Select(dx => new TileId(t.X + dx, t.Y + dy)))
            .Any(n => m.InBounds(n) && m.TerrainAt(n) == terrain && PoolFor(n, SignKind.Picked) != null && (terrain != Terrain.Forest || PoolFor(n, SignKind.Felled) != null)));
        var c = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .Where(t => m.TerrainAt(t).IsPassable() && m.TerrainAt(t) is not (Terrain.Water or Terrain.DeepWater) && m.CaveAt(t) == Cave.None)
            .OrderBy(t => Math.Abs(t.X - p.Tile.X) + Math.Abs(t.Y - p.Tile.Y)).ThenBy(t => t).Cast<TileId?>().FirstOrDefault(t => AllNear(t!.Value))
            ?? throw new InvalidOperationException($"The used scenario needs forest, plain, marsh and hills together; seed {w.Seed} has none");
        (p.Tile, p.Crossing) = (c, null);
        Sim.Step(w, new Wait(AgentId.Player), 1);
        var view = Sight.InView(w, p);
        var used = new List<TileId>();
        foreach (var terrain in terrains)
        {
            var tiles = view.Where(t => t != c && m.TerrainAt(t) == terrain && m.CaveAt(t) == Cave.None)
                .OrderBy(t => Math.Abs(t.X - c.X) + Math.Abs(t.Y - c.Y)).ThenBy(t => t).ToList();
            // Each column on the nearest tile left that has the ground for all of it.
            foreach (var column in columns)
                if (tiles.Cast<TileId?>().FirstOrDefault(t => !used.Contains(t!.Value) && column.All(k => PoolFor(t!.Value, k) != null)) is TileId t)
                {
                    foreach (var kind in column) Use(t, kind);
                    used.Add(t);
                }
        }
        foreach (var look in used)
        {
            (p.Tile, p.Crossing) = (look, null);
            Sim.Step(w, new Wait(AgentId.Player), 1);
        }
        (p.Tile, p.Crossing) = (c, null);
        Sim.Step(w, new Wait(AgentId.Player), 1);
    }
}
