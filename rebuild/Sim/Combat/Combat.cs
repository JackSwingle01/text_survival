using System.Numerics;
using System.Text.Json.Serialization;

namespace Survival;

/// Unaware is struck for half again; Alert is Wary, harder to approach.
public enum Awareness { Unaware, Alert, Engaged }

public enum Zone { Close, Near, Mid, Far }

/// How a fight ended, from team A's side.
public enum CombatResult { Victory, Defeat, Fled, AnimalFled, AnimalDisengaged }

/// Turn faces another target and costs the round. There is no Block or Dodge: every aware fighter
/// defends itself when struck (Combat.DefenceChance).
public enum CombatAction { Wait, Move, Advance, Retreat, Attack, Throw, ThrowStone, Shove, Intimidate, Flee, CallHelp, CallRetreat, PickUp, Turn, Chase }

/// How an animal-initiated fight opens. Only an Approach spreads a pack into a formation.
public enum Opening { Approach, CloseEncounter, Ambush }
public enum Formation { Cluster, BroadFront, Pincer, Surround }

/// A cell on the tactical grid: one metre square.
public readonly record struct Cell(int X, int Y)
{
    internal Vector2 Vector => new(X, Y);
    public double DistanceTo(Cell other) => Vector2.Distance(Vector, other.Vector);
    internal Vector2 DirectionTo(Cell other) => other.Vector - Vector;
    internal Cell Move(Vector2 direction, float metres) =>
        direction == Vector2.Zero ? this : Of(Vector + Vector2.Normalize(direction) * metres);
    internal Cell Toward(Cell target, float metres) => Move(target.Vector - Vector, metres);
    internal Cell Away(Cell target, float metres) => Move(Vector - target.Vector, metres);
    static Cell Of(Vector2 v) => new((int)Math.Round(v.X), (int)Math.Round(v.Y));
}

public sealed record Fighter(AgentId Agent, int Member = 0)
{
    /// Taken out of the agent's pack when the fight starts, given back after.
    public Gear? Weapon { get; init; }
    public double DetectionFactor { get; init; } = 1.0;
    public double BoldnessDelta { get; init; }
}

public sealed class CombatUnit
{
    public required AgentId Agent { get; init; }
    public required int Member { get; init; }
    /// 0 is team A, 1 is team B.
    public required int Team { get; init; }
    public Cell Position { get; set; }
    /// False once dead or fled. Team rosters never shrink, so the aftermath can see who fell.
    public bool InField { get; set; } = true;
    /// Read it through Combat.StateOf, which adds Down and Gone.
    public FighterState State { get; set; }
    /// 0-1: how near an unaware fighter is to knowing it is in a fight; once aware it stays at 1.
    public double AlertnessLevel { get; set; }
    /// The index in Encounter.Units of the fighter it faces.
    public int? Target { get; set; }
    /// Gone by running or breaking off: which way, and how many tiles on it ended up (100 m each, five at most).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Direction? FledHeading { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FledTiles { get; set; }
    /// Gone after a runner, not away from the fight.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool LeftChasing { get; set; }
    /// Run down this round: no defence, and no second flight, until the round ends.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool RunDown { get; set; }
    /// Whether it has turned to run in this fight: the chase instinct fires on the first time only.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool HasRun { get; set; }
    [JsonIgnore]
    public Awareness Awareness => State switch
    {
        FighterState.Unaware => Awareness.Unaware,
        FighterState.Wary => Awareness.Alert,
        FighterState.Pressing or FighterState.Standoff or FighterState.GivingGround or FighterState.Fleeing or FighterState.Gone or FighterState.Down => Awareness.Engaged,
    };
    public double DetectionFactor { get; set; } = 1.0;
    public double BoldnessDelta { get; set; }
    public Gear? Weapon { get; set; }
    public double SignalDelta { get; set; }
    public long SignalExpiresMinute { get; set; }
    public long? LastSignalMinute { get; set; }
    /// Fled, and since gone into another fight (Combat.Admit): nothing here reads its body again. It stays
    /// listed so Fight.Target indexes keep pointing at the same units.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Released { get; set; }
    /// Kept only while a watcher is attached (Combat.Record).
    [JsonIgnore] internal CombatAction? RoundAction { get; set; }
    [JsonIgnore] internal int? RoundTarget { get; set; }
}

/// Lives in World.Encounters to its aftermath, so a save taken mid-fight resumes it.
public sealed class Encounter
{
    public required TileId Tile { get; init; }
    public List<CombatUnit> Units { get; init; } = [];
    public int Rounds { get; set; }
    public Formation Formation { get; set; }
    /// Where team A's lead started, since a fire is where the people are.
    public Cell FireCell { get; set; }
    /// The unit that has just run from the player, waiting on whether the player gives chase.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? PendingFlight { get; set; }
    /// Weapons thrown and lying on the grid, to be picked up; the aftermath piles whatever is left.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<DroppedWeapon>? Dropped { get; set; }
    [JsonIgnore] public ICombatObserver? Observer { get; set; }
    /// What each agent in it was when the watching began: an animal gone with its last member is still named.
    [JsonIgnore] internal Dictionary<AgentId, Species>? ObservedSpecies { get; set; }
    [JsonIgnore] internal int RoundEventsFrom { get; set; }
}

/// One move a fighter could make now (Combat.Moves). Target is the enemy a Turn faces; Move names no cell, and goes
/// to one within ReachM (Combat.MoveCells), chosen when it is made.
public sealed record FightMove(CombatAction Action, int? Target, Refusal? Refused, int ReachM = 0);

public sealed record CombatTarget(int Index, AgentId Agent, int Member, double DistanceM, bool Facing, Refusal? TurnRefusal);

public sealed record DroppedWeapon(Cell At, Gear Weapon, AgentId ThrownBy);

/// What one deliberate action did. Refused actions changed nothing and drew no random numbers.
public sealed record ActionResult(Refusal? Refused = null, bool Hit = false, bool Dodged = false, bool Blocked = false, DamageResult? Damage = null);

/// One round is one minute. The player's rounds are Fight activities, so Sim.Step lives the minute
/// between the player's action and the others' turns. A headless fight takes no world time:
/// Encounter.Rounds is for the caller to charge.
public static partial class Combat
{
    public const int MapSize = 50;
    /// What every fight move costs: the round.
    public const int RoundSeconds = 60;
    public const int HeadlessRoundCap = 20;
    const int SignalCooldownMinutes = 5, SignalMinutes = 5;
    const double PickUpReachM = 1.5;
    const string StoneKind = "stone";
    public static double StoneKg => Items.GearKinds[StoneKind].BaseWeightKg;
    /// Neighbouring cells, diagonals too: a reach shorter than that still lands.
    public const double TouchingM = 1.5;

    /// A hunt is an Engaged player against Unaware prey; an ambush is the reverse.
    public static Encounter Create(World world, IReadOnlyList<Fighter> teamA, IReadOnlyList<Fighter> teamB, TileId tile,
        int distanceM, Awareness awarenessA, Awareness awarenessB, Opening? opening = null, List<WorldEvent>? events = null)
    {
        if (teamA.Count == 0 || teamB.Count == 0) throw new ArgumentException("Combat needs at least one fighter on each side");
        if (teamB.Any(f => f.Agent == AgentId.Player)) throw new ArgumentException("The player fights on team A: results are from team A's side");
        var all = teamA.Concat(teamB).ToList();
        if (all.Select(f => (f.Agent, f.Member)).Distinct().Count() != all.Count) throw new ArgumentException("A member cannot fight twice");
        var weapons = all.Where(f => f.Weapon != null).Select(f => f.Weapon!).ToList();
        if (weapons.Distinct().Count() != weapons.Count) throw new ArgumentException("One weapon cannot be wielded twice");
        foreach (var f in all) Admit(world, f, tile, into: null);

        int aY = MapSize / 6, bY = Math.Clamp(aY + distanceM, aY + 1, MapSize - 2);
        var enc = new Encounter { Tile = tile };
        void Add(IReadOnlyList<Fighter> team, int side, int y, Awareness awareness)
        {
            for (int i = 0; i < team.Count; i++)
            {
                var f = team[i];
                if (f.Weapon != null) Items.PackOf(world.Agent(f.Agent))!.Gear.Remove(f.Weapon);
                enc.Units.Add(new CombatUnit
                {
                    Agent = f.Agent,
                    Member = f.Member,
                    Team = side,
                    State = OpeningState(awareness),
                    AlertnessLevel = OpeningAlertnessLevel(awareness),
                    Position = new Cell(MapSize / 2 + (i % 3) * 2 - 2, y + i / 3),
                    Weapon = f.Weapon,
                    DetectionFactor = f.DetectionFactor,
                    BoldnessDelta = f.BoldnessDelta,
                });
            }
        }
        Add(teamA, 0, aY, awarenessA);
        Add(teamB, 1, bY, awarenessB);
        if (opening is Opening o) Place(world, enc, o, distanceM, world.Rng("combat", teamA[0].Agent));
        foreach (var u in enc.Units) u.Target = enc.Units.IndexOf(NearestEnemy(enc, u)!);
        enc.FireCell = (enc.Units.FirstOrDefault(IsPlayer) ?? enc.Units[0]).Position;
        world.Encounters.Add(enc);
        // A person awake beside a fight stops what they are at, and their mind chooses whether to help; an animal is not stopped.
        foreach (var bystander in Nearby.At(world, tile).Where(a => all.All(f => f.Agent != a.Id)))
            if (bystander is { Mind.FromInput: false, Doing: Doing d } && Fauna.HasHands(bystander) && Sim.Looks(bystander, d.Activity)) Sim.EndDoing(world, bystander, events ?? []);
        return enc;
    }

    static FighterState OpeningState(Awareness a) => a switch
    {
        Awareness.Unaware => FighterState.Unaware,
        Awareness.Alert => FighterState.Wary,
        Awareness.Engaged => FighterState.Standoff,
    };

    static double OpeningAlertnessLevel(Awareness a) => a switch { Awareness.Unaware => 0, Awareness.Alert => NoticeAlertnessDelta, Awareness.Engaged => 1 };

    public static CombatUnit Join(World world, Encounter enc, Fighter f, int team)
    {
        if (IsOver(enc)) throw new InvalidOperationException("The fight is over");
        if (team == 1 && f.Agent == AgentId.Player) throw new ArgumentException("The player fights on team A");
        var agent = world.Agent(f.Agent);
        Admit(world, f, enc.Tile, into: enc);
        var anchor = Field(enc).FirstOrDefault(u => u.Team == team) ?? throw new InvalidOperationException($"Team {team} has nobody left to join");
        var occupied = Field(enc).Select(u => u.Position).ToHashSet();
        var entry = Enumerable.Range(1, MapSize - 2)
            .SelectMany(i => new[] { new Cell(i, 1), new Cell(i, MapSize - 2), new Cell(1, i), new Cell(MapSize - 2, i) })
            .Where(p => !occupied.Contains(p)).OrderBy(p => p.DistanceTo(anchor.Position))
            .Cast<Cell?>().FirstOrDefault() ?? throw new InvalidOperationException("No free edge to enter from");
        if (f.Weapon != null) Items.PackOf(agent)!.Gear.Remove(f.Weapon);
        var unit = new CombatUnit
        {
            Agent = f.Agent,
            Member = f.Member,
            Team = team,
            Position = entry,
            State = FighterState.Standoff,
            AlertnessLevel = 1,
            Weapon = f.Weapon,
            DetectionFactor = f.DetectionFactor,
            BoldnessDelta = f.BoldnessDelta,
        };
        enc.Units.Add(unit);
        unit.Target = enc.Units.IndexOf(NearestEnemy(enc, unit)!);
        return unit;
    }

    /// Units name members by index and an aftermath reorders them, so an agent that fled another fight still
    /// under way is released from it first; one that lost a member there stays until its aftermath takes the dead.
    static void Admit(World world, Fighter f, TileId tile, Encounter? into)
    {
        var agent = world.Agent(f.Agent);
        if (f.Member < 0 || f.Member >= agent.Members.Count)
            throw new ArgumentOutOfRangeException(nameof(f), f.Member, $"{f.Agent} has {agent.Members.Count} members");
        if (!Body.IsAlive(agent.Members[f.Member])) throw new ArgumentException($"{f.Agent} member {f.Member} is dead");
        if (agent.Tile != tile) throw new ArgumentException($"{f.Agent} is on {agent.Tile}, not {tile}");
        var left = world.Encounters.Where(e => e != into).SelectMany(e => e.Units).Where(u => u.Agent == f.Agent && !u.Released).ToList();
        if (left.Any(u => u.InField || !Alive(world, u)))
            throw new InvalidOperationException($"{f.Agent} is already in another fight");
        if (into != null && into.Units.Any(u => u.Agent == f.Agent && u.Member == f.Member))
            throw new InvalidOperationException($"{f.Agent} member {f.Member} is already fighting");
        foreach (var u in left)
        {
            if (u.Weapon != null) Items.PackOf(agent)!.Gear.Add(u.Weapon);
            u.Weapon = null;
            u.Released = true;
        }
        if (f.Weapon is not Gear weapon) return;
        if (Items.Def(weapon).Weapon == null) throw new ArgumentException($"{Items.Def(weapon).Name} is not a weapon");
        if (Items.PackOf(agent)?.Gear.Contains(weapon) != true)
            throw new ArgumentException($"{Items.Def(weapon).Name} is not in {f.Agent}'s pack");
    }

    /// A person stands alone; rival packs meeting on a tile are two sides.
    public static List<Agent> Side(World world, Agent agent)
    {
        var side = new List<Agent> { agent };
        var here = Nearby.At(world, agent.Tile);
        for (int i = 0; i < here.Count; i++)
            if (OnSide(world, agent, here[i])) side.Add(here[i]);
        return side;
    }

    public static bool OnSide(World world, Agent agent, Agent other) =>
        Company.IsKin(agent, other) && other.Tile == agent.Tile && !Sim.Held(world, other.Id);

    public static List<Fighter> SendSide(World world, AgentId lead, int maxExtra = 3)
    {
        var others = Side(world, world.Agent(lead)).Skip(1).Select(a => a.Id).ToList();
        var rng = world.Rng("combat", lead);
        int extra = Math.Min(others.Count, maxExtra) is int max and > 0 ? rng.NextInt(max + 1) : 0;
        for (int i = others.Count - 1; i > 0; i--) { int j = rng.NextInt(i + 1); (others[i], others[j]) = (others[j], others[i]); }
        return [new Fighter(lead), .. others.Take(extra).Select(id => new Fighter(id))];
    }

    /// A herd of more fights as one of this many (SendSide's lead and three).
    public const int KillChanceHerds = 4;

    /// Measured from headless hunts (species.json killChances).
    public static double KillChance(Species predator, int hunters, Species quarry, int herd) =>
        Chance(Content.Tables.KillChances, predator, hunters, quarry, herd);

    static double Chance(IReadOnlyDictionary<Species, IReadOnlyDictionary<Species, IReadOnlyList<IReadOnlyList<double>>>> table,
        Species predator, int hunters, Species quarry, int herd)
    {
        if (hunters < 1 || herd < 1 || !table.TryGetValue(predator, out var quarries)
            || !quarries.TryGetValue(quarry, out var rows)) return 0;
        return rows[Math.Min(hunters, rows.Count) - 1][Math.Min(herd, KillChanceHerds) - 1];
    }

    public static double InjuryChance(Species predator, int hunters, Species quarry, int herd) =>
        Chance(Content.Tables.InjuryChances, predator, hunters, quarry, herd);

    public static bool Hunts(Species predator) => Content.Tables.KillChances.ContainsKey(predator);

    public static bool Hunts(Species predator, Species quarry) => Content.Tables.KillChances.GetValueOrDefault(predator)?.ContainsKey(quarry) == true;

    const double ActiveHoursBoldnessDelta = 0.1;

    /// Hunger and learned fear live on the mind and body (Fauna), so callers pass them in.
    public static double Boldness(World world, AgentId who, BodyState target, Species targetSpecies, bool defending = false,
        double hunger = 0, double fear = 0, int othersWithTarget = 0) =>
        Boldness(world, who, (target, targetSpecies), defending, hunger, fear, othersWithTarget);

    /// With no target, as beside a fire alone, nothing about one adds to it.
    static double Boldness(World world, AgentId who, (BodyState Body, Species Species)? target, bool defending, double hunger, double fear,
        int othersWithTarget = 0)
    {
        var agent = world.Agent(who);
        var t = SpeciesTable.Of(agent.Species).Temperament;
        if (t.Cap <= 0) return 0;
        double bold = t.Base + (Side(world, agent).Count - othersWithTarget) * t.PerMember;
        if (hunger > t.HungryAt) bold += t.HungerBonus;
        if (hunger > t.StarvingAt) bold += t.HungerBonus;
        if (defending) bold += t.DefendBonus;
        if (target is var (body, species))
        {
            if (Bleeding.IsBleeding(body) || Effects.Severity(body, EffectKind.Bloody) > 0.3) bold += 0.15;
            if (SpeciesTable.SpeedPct(species, body) < 0.5) bold += 0.2;
            if (Body.Fitness(body, species) < 0.7) bold += 0.1;
        }
        if (Fauna.ActiveNow(world, agent.Species)) bold += ActiveHoursBoldnessDelta;
        if (fear > 0) bold *= 1.0 - fear;
        return Math.Clamp(bold, 0, t.Cap);
    }

    public static Formation SelectFormation(Species species, int count, Rng rng)
    {
        int roll = rng.NextInt(100);
        if (count < 2) return Formation.Cluster;
        if (species == Species.Hyena) return roll < 70 ? Formation.Cluster : Formation.BroadFront;
        if (species != Species.Wolf) return Formation.Cluster;
        if (count == 2) return roll < 60 ? Formation.Cluster : roll < 90 ? Formation.BroadFront : Formation.Pincer;
        return roll < 35 ? Formation.Cluster : roll < 70 ? Formation.BroadFront : roll < 90 ? Formation.Pincer : Formation.Surround;
    }

    public static void Place(World world, Encounter enc, Opening opening, int distanceM, Rng rng, Formation? formation = null)
    {
        var center = new Cell(MapSize / 2 + rng.NextInt(5) - 2, MapSize / 2 + rng.NextInt(5) - 2);
        var occupied = new HashSet<Cell>();
        var teamA = enc.Units.Where(u => u.Team == 0).ToList();
        var teamB = enc.Units.Where(u => u.Team == 1).ToList();
        var anchor = teamA.FirstOrDefault(IsPlayer) ?? teamA[0];
        anchor.Position = center;
        occupied.Add(center);
        foreach (var ally in teamA.Where(u => u != anchor)) ally.Position = TakeFree(center, occupied, rng, 4);

        var lead = StatsOf(world, teamB[0]);
        var selected = opening == Opening.Approach && lead.IsAnimal
            ? formation ?? SelectFormation(world.Agent(teamB[0].Agent).Species, teamB.Count, rng)
            : Formation.Cluster;
        enc.Formation = selected;
        double bearing = rng.NextDouble() * Math.Tau;
        for (int i = 0; i < teamB.Count; i++)
        {
            double angle = bearing + selected switch
            {
                Formation.BroadFront => Spread(i, teamB.Count, Math.PI / 2),
                Formation.Pincer => (i % 2) * Math.PI * 0.8 + (i / 2) * 0.12,
                Formation.Surround => i * Math.Tau / teamB.Count + (rng.NextDouble() - 0.5) * 0.25,
                Formation.Cluster => Spread(i, teamB.Count, 0.2),
            };
            double dx = Math.Cos(angle), dy = Math.Sin(angle);
            int inset = 2 + rng.NextInt(4);
            double edgeRadius = Math.Min(
                Math.Abs(dx) < 0.0001 ? double.PositiveInfinity : (dx > 0 ? MapSize - 1 - inset - center.X : center.X - inset) / Math.Abs(dx),
                Math.Abs(dy) < 0.0001 ? double.PositiveInfinity : (dy > 0 ? MapSize - 1 - inset - center.Y : center.Y - inset) / Math.Abs(dy));
            double radius = opening == Opening.Approach ? edgeRadius : Math.Min(Math.Max(2, distanceM), edgeRadius);
            var desired = new Cell((int)Math.Round(center.X + dx * radius), (int)Math.Round(center.Y + dy * radius));
            teamB[i].Position = TakeFree(desired, occupied, rng);
        }
    }

    static double Spread(int index, int count, double width) => count <= 1 ? 0 : width * (index / (double)(count - 1) - 0.5);

    static Cell TakeFree(Cell desired, HashSet<Cell> occupied, Rng rng, int clusterRadius = 0)
    {
        var free = Enumerable.Range(1, MapSize - 2)
            .SelectMany(x => Enumerable.Range(1, MapSize - 2).Select(y => new Cell(x, y)))
            .Where(p => !occupied.Contains(p)).ToList();
        var nearby = free.Where(p => p.DistanceTo(desired) <= clusterRadius).ToList();
        var chosen = nearby.Count > 0 ? nearby[rng.NextInt(nearby.Count)] : free.OrderBy(p => p.DistanceTo(desired)).First();
        occupied.Add(chosen);
        return chosen;
    }

    public static bool IsPlayer(CombatUnit u) => u.Agent == AgentId.Player;
    public static IEnumerable<CombatUnit> Field(Encounter enc) => enc.Units.Where(u => u.InField);
    static IEnumerable<CombatUnit> Enemies(Encounter enc, CombatUnit u) => Field(enc).Where(o => o.Team != u.Team);
    static IEnumerable<CombatUnit> Allies(Encounter enc, CombatUnit u) => Field(enc).Where(o => o.Team == u.Team && o != u);
    public static CombatUnit? NearestEnemy(Encounter enc, CombatUnit u) =>
        Enemies(enc, u).OrderBy(e => u.Position.DistanceTo(e.Position)).FirstOrDefault();
    public static bool IsOver(Encounter enc) => !Field(enc).Any(u => u.Team == 0) || !Field(enc).Any(u => u.Team == 1);
    public static Encounter? EncounterOf(World world, AgentId who) => world.Encounters.FirstOrDefault(e => e.Units.Any(u => u.Agent == who && !u.Released));
    public static CombatUnit UnitOf(Encounter enc, AgentId who) =>
        enc.Units.FirstOrDefault(u => u.Agent == who && !u.Released) ?? throw new KeyNotFoundException($"{who} is not in this fight");

    public static BodyState BodyOf(World world, CombatUnit u)
    {
        var members = world.Agent(u.Agent).Members;
        if (u.Member >= members.Count) throw new InvalidOperationException($"{u.Agent} lost member {u.Member} mid-fight");
        return members[u.Member];
    }
    static Species SpeciesOf(World world, CombatUnit u) => world.Agent(u.Agent).Species;
    static SpeciesStats StatsOf(World world, CombatUnit u) => SpeciesTable.Of(SpeciesOf(world, u));

    /// Null at speed zero: it cannot run, dodge, give chase or get away.
    public static Running? RunningOf(World world, CombatUnit u)
    {
        var agent = world.Agent(u.Agent);
        return SpeciesTable.RunningIfAble(agent.Species, BodyOf(world, u), LoadOf(agent), Items.CarriedKg(agent));
    }

    static AbilityContext LoadOf(Agent agent) => new(EncumbrancePct: Items.EncumbrancePct(agent));

    static Refusal? CannotRun(World world, CombatUnit u) =>
        RunningOf(world, u) == null ? Crippled.Refusal(BodyOf(world, u), Faculty.Speed, LoadOf(world.Agent(u.Agent))) : null;
    static bool Alive(World world, CombatUnit u) => Body.IsAlive(BodyOf(world, u));

    public static Zone ZoneOf(double distanceM) => distanceM switch
    {
        <= 1 => Zone.Close,
        <= 3 => Zone.Near,
        <= 15 => Zone.Mid,
        _ => Zone.Far,
    };

    /// Only a chosen Move or Flee leaves the field.
    static Cell OnTheGrid(Cell p) => new(Math.Clamp(p.X, 0, MapSize - 1), Math.Clamp(p.Y, 0, MapSize - 1));

    static bool InBounds(Cell p) => p.X >= 0 && p.X < MapSize && p.Y >= 0 && p.Y < MapSize;

    public static CombatResult Result(World world, Encounter enc)
    {
        var player = enc.Units.FirstOrDefault(IsPlayer);
        if (player != null && !Alive(world, player)) return CombatResult.Defeat;
        // A player who went after a runner that got away drove it off; one who left any other way fled.
        if (player != null && !player.InField) return player.LeftChasing && !Field(enc).Any(u => u.Team == 1) ? CombatResult.AnimalFled : CombatResult.Fled;
        var listed = enc.Units.Where(u => !u.Released).ToList();
        if (!listed.Any(u => u.Team == 1 && Alive(world, u))) return CombatResult.Victory;
        if (!listed.Any(u => u.Team == 0 && Alive(world, u))) return CombatResult.Defeat;
        if (!Field(enc).Any(u => u.Team == 0)) return CombatResult.Fled;
        if (!Field(enc).Any(u => u.Team == 1)) return CombatResult.AnimalFled;
        return CombatResult.AnimalDisengaged;
    }

    /// The moves open now that need no target or cell (Moves, without the facings and Move).
    public static IReadOnlyList<CombatAction> Actions(World world, Encounter enc, CombatUnit unit) =>
        Moves(world, enc, unit).Where(m => m.Target == null && m.Action != CombatAction.Move && m.Refused == null).Select(m => m.Action).ToList();

    /// Every move a fighter could make now, each with its refusal: facing each enemy (nearest first), every move
    /// that needs neither a target nor a cell, then Move. The one list: Verbs offers the player's, the combat mind
    /// chooses among its own.
    public static IReadOnlyList<FightMove> Moves(World world, Encounter enc, CombatUnit unit)
    {
        var moves = new List<FightMove>();
        foreach (var t in Targets(world, enc, unit))
            moves.Add(new(CombatAction.Turn, t.Index, t.Facing ? new("You are already facing them.") : t.TurnRefusal));
        foreach (var a in Enum.GetValues<CombatAction>())
            if (a is not (CombatAction.Move or CombatAction.Turn)) moves.Add(new(a, null, Refusal(world, enc, unit, a)));
        // Move's refusal names no cell but for distance, and a one-metre step is within any allowance: what it says, every cell says.
        var refused = Refusal(world, enc, unit, CombatAction.Move, to: unit.Position with { X = unit.Position.X + 1 });
        moves.Add(new(CombatAction.Move, null, refused, refused == null ? Allowance(world, unit) : 0));
        return moves;
    }

    /// The cells a Move may go to: on the grid, free, and within ReachM.
    public static IEnumerable<Cell> MoveCells(World world, Encounter enc, CombatUnit unit, int reachM)
    {
        var p = unit.Position;
        for (int y = p.Y - reachM; y <= p.Y + reachM; y++)
            for (int x = p.X - reachM; x <= p.X + reachM; x++)
            {
                var c = new Cell(x, y);
                if (c != p && InBounds(c) && p.DistanceTo(c) <= reachM && !Field(enc).Any(o => o != unit && o.Position == c && Alive(world, o)))
                    yield return c;
            }
    }

    public static IReadOnlyList<CombatTarget> Targets(World world, Encounter enc, CombatUnit u) =>
        Enemies(enc, u).OrderBy(e => u.Position.DistanceTo(e.Position)).ThenBy(e => enc.Units.IndexOf(e))
            .Select(e => new CombatTarget(enc.Units.IndexOf(e), e.Agent, e.Member, u.Position.DistanceTo(e.Position), TargetOf(enc, u) == e,
                TargetOf(enc, u) == e ? null : Refusal(world, enc, u, CombatAction.Turn, e)))
            .ToList();

    /// The player's state follows from the action, so only an AI fighter's state refuses it. Naming
    /// another target is Turn, which faces it and costs the round.
    public static Refusal? Refusal(World world, Encounter enc, CombatUnit unit, CombatAction action, CombatUnit? target = null, Cell? to = null)
    {
        if (!unit.InField) return new("You are out of the fight.");
        if (IsDown(world, unit)) return action == CombatAction.Wait ? null : new("You are down.");
        if (!IsPlayer(unit) && !StateAllows(unit.State, action)) return new($"Not while {unit.State}.");
        var current = TargetOf(enc, unit);
        if (action == CombatAction.Turn)
            return target == null ? new("Choose whom to face.") : !target.InField || target.Team == unit.Team ? new("No available target.")
                : target == current ? new("You are already facing them.") : null;
        if (target != null && target != current) return new("Turn to face them first.");
        switch (action)
        {
            case CombatAction.Flee: return unit.RunDown ? new("You were run down.") : CannotRun(world, unit);
            case CombatAction.Chase: return ChaseOffer(world, enc, unit) == null ? new("Nobody is running from you.") : CannotRun(world, unit);
            case CombatAction.Advance or CombatAction.Retreat or CombatAction.Move when CannotRun(world, unit) is { } lame: return lame;
            case CombatAction.Wait: return null;
            case CombatAction.PickUp:
                return unit.Weapon != null ? new("Your hands are full.") : DroppedNear(enc, unit) == null ? new("Nothing to pick up within reach.") : null;
            case CombatAction.CallHelp or CombatAction.CallRetreat:
                return !Hearers(world, enc, unit).Any() ? new("Nobody is with you to hear it.")
                    : unit.LastSignalMinute is long last && world.Minute - last < SignalCooldownMinutes ? new("You called out a moment ago.") : null;
            case CombatAction.Move:
                if (to is not Cell cell) return new("Choose where to move.");
                double metres = unit.Position.DistanceTo(cell);
                if (metres == 0) return new("You are already there.");
                return metres > Allowance(world, unit) ? new("That's too far to move in one action.") : null;
        }
        target = current;
        if (target == null) return new("No available target.");
        double distance = unit.Position.DistanceTo(target.Position);
        var zone = ZoneOf(distance);
        var nearestZone = ZoneOf(unit.Position.DistanceTo((NearestEnemy(enc, unit) ?? target).Position));
        return action switch
        {
            CombatAction.Attack when distance > StrikeRangeM(world, unit) => new("Out of reach."),
            CombatAction.Shove when zone != Zone.Close => new("Requires close range."),
            // Near too: a bear's bluff is met at a few metres.
            CombatAction.Intimidate when nearestZone == Zone.Close => new("Requires near range or further."),
            CombatAction.Throw when unit.Weapon == null => new("No weapon to throw."),
            CombatAction.Throw when Items.Def(unit.Weapon!).Weapon!.Thrown == null => new("That is not made to be thrown."),
            CombatAction.Throw or CombatAction.ThrowStone when zone is not (Zone.Mid or Zone.Far) => new("Requires mid or far range."),
            CombatAction.ThrowStone when zone != Zone.Mid => new("Stones require mid range."),
            CombatAction.ThrowStone when StonesHeldKg(world, unit) <= 0 => new("No stones to throw.", new MissingResource([Resource.Stone], StoneKg, 1)),
            CombatAction.Throw when distance > Items.Def(unit.Weapon!).Weapon!.Thrown!.RangeM => new("Beyond weapon range."),
            CombatAction.ThrowStone when distance > Stone.Thrown!.RangeM => new("Beyond weapon range."),
            CombatAction.Wait or CombatAction.Move or CombatAction.Advance or CombatAction.Retreat or CombatAction.Attack or CombatAction.Throw
                or CombatAction.ThrowStone or CombatAction.Shove or CombatAction.Intimidate or CombatAction.Flee or CombatAction.CallHelp
                or CombatAction.CallRetreat or CombatAction.PickUp or CombatAction.Turn or CombatAction.Chase => null,
        };
    }

    static double StonesHeldKg(World world, CombatUnit unit) => Items.PackOf(world.Agent(unit.Agent)) is { } pack ? Items.Have(pack, Resource.Stone) : 0;

    static DroppedWeapon? DroppedNear(Encounter enc, CombatUnit unit) =>
        enc.Dropped?.Where(d => d.At.DistanceTo(unit.Position) <= PickUpReachM).OrderBy(d => d.At.DistanceTo(unit.Position)).FirstOrDefault();

    public static ActionResult Apply(World world, Encounter enc, CombatUnit unit, CombatAction action, List<WorldEvent> events,
        CombatUnit? target = null, Cell? to = null)
    {
        if (Refusal(world, enc, unit, action, target, to) is { } refused) return new ActionResult(refused);
        if (action == CombatAction.Turn)
        {
            unit.Target = enc.Units.IndexOf(target!);
            Record(enc, unit, action, target);
            return new ActionResult();
        }
        target = TargetOf(enc, unit);
        Record(enc, unit, action, target);
        var result = new ActionResult();
        switch (action)
        {
            case CombatAction.Wait: break;
            case CombatAction.Move: Walk(world, enc, unit, to!.Value, events); break;
            case CombatAction.Advance: Walk(world, enc, unit, unit.Position.Toward(target!.Position, Allowance(world, unit)), events); break;
            case CombatAction.Retreat: Walk(world, enc, unit, unit.Position.Away(target!.Position, Allowance(world, unit)), events); break;
            case CombatAction.Attack: result = Attack(world, enc, unit, target!, events); break;
            case CombatAction.Throw: result = Throw(world, enc, unit, target!, events); break;
            case CombatAction.ThrowStone:
                Items.TakePieces(Items.PackOf(world.Agent(unit.Agent))!, Resource.Stone, 1);
                result = ThrowStone(world, enc, unit, target!, events);
                break;
            case CombatAction.PickUp:
                var lying = DroppedNear(enc, unit)!;
                enc.Dropped!.Remove(lying);
                unit.Weapon = lying.Weapon;
                break;
            case CombatAction.Shove: result = Shove(world, enc, unit, target!); break;
            case CombatAction.Intimidate: Intimidate(world, enc, unit); break;
            case CombatAction.Flee: Flight(world, enc, unit); break;
            case CombatAction.Chase: PlayerChase(world, enc, unit); break;
            case CombatAction.CallHelp or CombatAction.CallRetreat: Signal(world, enc, unit, action == CombatAction.CallRetreat); break;
            default: throw new NotSupportedException($"No rule for {action}");
        }
        Sweep(world, enc, events, unit.Agent);
        return result;
    }

    /// A round fought by the player: its action at the start of the minute, the rest of the fight after it.
    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<Fight>("fight")
        {
            Refuse = Refusal,
            Round = Act,
            Minute = (world, _, d, events) => EndRound(world, (Fight)d.Activity, events),
            AsleepMay = f => f.Action == CombatAction.Wait,
            Holds = Survival.Hold.Fighting,
            Page = _ => "fight",
        },
    ];

    internal static Refusal? Refusal(World world, Fight fight)
    {
        if (fight.Who != AgentId.Player) return new("Only the player fights round by round; others fight through the AI.");
        if (EncounterOf(world, fight.Who) is not Encounter enc) return new("You are not in a fight.");
        var me = UnitOf(enc, fight.Who);
        if (fight.Target is int i)
        {
            if (i < 0 || i >= enc.Units.Count) return new("No such fighter.");
            // Naming someone else spends the round turning to face them, whatever the action.
            if (enc.Units[i] != TargetOf(enc, me) || fight.Action == CombatAction.Turn)
                return Refusal(world, enc, me, CombatAction.Turn, enc.Units[i]);
        }
        return Refusal(world, enc, me, fight.Action, null, fight.To);
    }

    static CombatAction RoundAction(Encounter enc, CombatUnit me, Fight fight) =>
        fight.Target is int i && enc.Units[i] != TargetOf(enc, me) ? CombatAction.Turn : fight.Action;

    internal static string? Act(World world, Fight fight, List<WorldEvent> events)
    {
        if (Refusal(world, fight) is { } refused) return refused.Reason;
        var enc = EncounterOf(world, fight.Who)!;
        var unit = UnitOf(enc, fight.Who);
        var start = unit.Position;
        enc.RoundEventsFrom = events.Count;
        var action = RoundAction(enc, unit, fight);
        if (action != CombatAction.Chase) LetGo(world, enc);
        Apply(world, enc, unit, action, events, action == CombatAction.Turn ? enc.Units[fight.Target!.Value] : null, fight.To);
        PlayerState(world, enc, unit, action, start);
        if (unit.InField) RunDetection(world, enc, unit, huntingSkill: 0, ExposureMeters(action, start, unit.Position));
        return null;
    }

    public static readonly StopReason FightOver = StopReason.Finished("fight over");

    internal static StopReason? EndRound(World world, Fight fight, List<WorldEvent> events)
    {
        var enc = EncounterOf(world, fight.Who) ?? throw new InvalidOperationException($"{fight.Who} has no fight to finish");
        var me = UnitOf(enc, fight.Who);
        // Everyone else in the field lived this minute already, on the scheduler (Sim.LiveBodies), before the player's.
        Sweep(world, enc, events, by: null);
        foreach (var u in enc.Units.Where(u => u.SignalDelta != 0 && world.Minute >= u.SignalExpiresMinute))
        {
            u.BoldnessDelta -= u.SignalDelta;
            u.SignalDelta = 0;
        }
        // A snapshot, so a unit falling mid-round costs no one else a turn.
        if (me.InField)
            foreach (var u in Field(enc).Where(u => !IsPlayer(u)).ToList())
            {
                if (IsOver(enc)) break;
                AiTurn(world, enc, u, events);
            }
        BreakOffs(world, enc);
        foreach (var u in enc.Units) u.RunDown = false;
        enc.Rounds++;
        ReTarget(world, enc, me);
        if (enc.Observer != null) Report(world, enc, events.Skip(enc.RoundEventsFrom).ToList());
        if (me.InField && !IsOver(enc)) return null;
        Finish(world, enc, events);
        return Alive(world, me) ? FightOver : StopReason.Died;
    }

    /// No fight outlives the player's part in it.
    internal static void Finish(World world, Encounter enc, List<WorldEvent> events)
    {
        LetGo(world, enc);
        Sweep(world, enc, events, by: null);
        RunRounds(world, enc, events, HeadlessRoundCap);
        Aftermath(world, enc, Result(world, enc), events);
    }

    public static CombatResult ResolveHeadless(World world, Encounter enc, List<WorldEvent> events)
    {
        if (!world.Encounters.Contains(enc)) throw new InvalidOperationException("That fight is not under way");
        if (Field(enc).Any(IsPlayer)) throw new InvalidOperationException("Headless combat cannot include the player; the player fights through Fight activities");
        RunRounds(world, enc, events, HeadlessRoundCap);
        var result = Result(world, enc);
        Aftermath(world, enc, result, events);
        return result;
    }

    /// Enemies may notice each unit as it acts, so an ambushed herd wakes up as the pack closes in.
    static void RunRounds(World world, Encounter enc, List<WorldEvent> events, int maxRounds)
    {
        for (int round = 0; round < maxRounds && !IsOver(enc); round++)
        {
            int from = events.Count;
            foreach (var unit in Field(enc).ToList())
            {
                if (IsOver(enc)) break;
                var before = unit.Position;
                AiTurn(world, enc, unit, events);
                if (unit.InField) RunDetection(world, enc, unit, huntingSkill: 0, ExposureMeters(before, unit.Position));
            }
            // Wounds tick without world.Minute moving. Each body lives its next unlived minute and marks it
            // (WoundsLivedThroughMinute) for the scheduler to skip, so every body lives every minute once.
            foreach (var u in Field(enc).ToList())
            {
                var body = BodyOf(world, u);
                Body.TickWounds(body, world.Rng("body", u.Agent));
                // An animal burns and mends in the minute it bleeds (Fauna.Tick).
                if (world.Agent(u.Agent) is { } animal && !Sim.LivesTheFullBody(animal.Species) && Body.IsAlive(body)) Fauna.Live(world, animal, body, sleeping: false);
                body.WoundsLivedThroughMinute = Math.Max(body.WoundsLivedThroughMinute, world.Minute - 1) + 1;
            }
            Sweep(world, enc, events, by: null);
            BreakOffs(world, enc);
            foreach (var u in enc.Units) u.RunDown = false;
            enc.Rounds++;
            if (enc.Observer != null) Report(world, enc, events.Skip(from).ToList());
        }
    }

    /// Paid for as metabolic work: a shove or a dodge's metre is not walked.
    internal static void Walk(World world, Encounter enc, CombatUnit unit, Cell destination, List<WorldEvent> events)
    {
        var from = unit.Position;
        Move(world, enc, unit, destination);
        if (RunningOf(world, unit) is { } running) Body.Cover(BodyOf(world, unit), running, from.DistanceTo(unit.Position));
        MeetBraced(world, enc, unit, from, events);
    }

    public static double StrikeRangeM(World world, CombatUnit u) =>
        Math.Max(TouchingM, u.Weapon is Gear g ? Items.Def(g).Weapon!.ReachM : StatsOf(world, u).ReachM);

    /// The longer reach strikes first.
    public static double WeaponWorth(Weapon w) => w.Damage * Math.Max(TouchingM, w.ReachM) / TouchingM;

    /// Nothing more than reach decides it, so a spear braces against a wolf and a tusk against a person.
    static void MeetBraced(World world, Encounter enc, CombatUnit mover, Cell from, List<WorldEvent> events)
    {
        double moverRangeM = StrikeRangeM(world, mover);
        foreach (var braced in Enemies(enc, mover).ToList())
        {
            if (!mover.InField || IsDown(world, mover)) return;
            if (TargetOf(enc, braced) != mover || IsDown(world, braced) || Body.IsAsleep(BodyOf(world, braced))
                || StateOf(world, braced) is not (FighterState.Standoff or FighterState.GivingGround)) continue;
            double rangeM = StrikeRangeM(world, braced);
            if (rangeM > moverRangeM && from.DistanceTo(braced.Position) > rangeM && Refusal(world, enc, braced, CombatAction.Attack) == null)
                Attack(world, enc, braced, mover, events);
        }
    }

    /// How enemies take it is read once a round (RoundBoldness), not off each step.
    internal static void Move(World world, Encounter enc, CombatUnit unit, Cell destination)
    {
        // The grid's edge holds: a fighter leaves only by running (Flight) or breaking off.
        unit.Position = ResolveDestination(world, enc, OnTheGrid(destination), unit);
    }

    static Cell ResolveDestination(World world, Encounter enc, Cell destination, CombatUnit mover)
    {
        bool Occupied(Cell p) => Field(enc).Any(u => u != mover && u.Position == p && Alive(world, u));
        if (!Occupied(destination)) return destination;
        var free = new List<Cell>();
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                var p = new Cell(destination.X + dx, destination.Y + dy);
                if ((dx != 0 || dy != 0) && InBounds(p) && !Occupied(p)) free.Add(p);
            }
        return free.Count == 0 ? mover.Position : free[world.Rng("combat", mover.Agent).NextInt(free.Count)];
    }

    static ActionResult Attack(World world, Encounter enc, CombatUnit attacker, CombatUnit defender, List<WorldEvent> events)
    {
        Exert(world, attacker);
        return world.Rng("combat", attacker.Agent).NextDouble() < 0.9 ? Strike(world, enc, attacker, defender, AverageBlow(world, attacker), events) : new ActionResult();
    }

    static void Exert(World world, CombatUnit u)
    {
        if (RunningOf(world, u) is { } running) Body.Burst(BodyOf(world, u), running);
    }

    static ActionResult Throw(World world, Encounter enc, CombatUnit attacker, CombatUnit target, List<WorldEvent> events)
    {
        var weapon = attacker.Weapon ?? throw new InvalidOperationException("No weapon to throw");
        Exert(world, attacker);
        double chance = ThrowChance(world, attacker, target, weapon);
        var at = target.Position;
        var result = world.Rng("combat", attacker.Agent).NextDouble() < chance
            ? Strike(world, enc, attacker, target, AverageThrow(world, attacker, Items.Def(weapon).Weapon!), events) : new ActionResult();
        attacker.Weapon = null; // after the strike: it is named by the weapon
        (enc.Dropped ??= []).Add(new DroppedWeapon(at, weapon, attacker.Agent));
        return result;
    }

    public static double ThrowChance(World world, CombatUnit attacker, CombatUnit target, Gear weapon) =>
        Items.Def(weapon).Weapon!.Thrown is ThrownWeapon t ? ThrownChance(world, attacker, target, t) : 0;

    public static double StoneChance(World world, CombatUnit attacker, CombatUnit target) => ThrownChance(world, attacker, target, Stone.Thrown!);

    static double ThrownChance(World world, CombatUnit attacker, CombatUnit target, ThrownWeapon t) =>
        ThrownAccuracy(attacker.Position.DistanceTo(target.Position), t.RangeM, t.Accuracy, BodyOf(world, target).WeightKg);

    internal static Weapon Stone => Items.GearKinds[StoneKind].Weapon!;

    /// Too quick to dodge or block. Needs no weapon in hand.
    static ActionResult ThrowStone(World world, Encounter enc, CombatUnit attacker, CombatUnit target, List<WorldEvent> events)
    {
        Exert(world, attacker);
        var rng = world.Rng("combat", attacker.Agent);
        if (rng.NextDouble() >= StoneChance(world, attacker, target)) return new ActionResult();
        var (amount, type) = Luck(AverageThrow(world, attacker, Stone), rng);
        amount *= AwarenessDamageFactor(target.Awareness);
        Engage(world, enc, target);
        var damage = Hurt(world, enc, target, amount, type, StrikerOf(world, attacker, thrown: "thrown stone"),
            new WoundMaker(SpeciesOf(world, attacker)), events);
        AfterHit(world, enc, attacker, target, events);
        return new ActionResult(Hit: true, Damage: damage);
    }

    /// A block wears the weapon; either defence gives a metre, so a weapon never makes it worse than none.
    static ActionResult Strike(World world, Encounter enc, CombatUnit attacker, CombatUnit defender, (double Amount, DamageType Type) blow,
        List<WorldEvent> events)
    {
        if (DefenceChance(world, enc, defender, attacker) is double defence and > 0 && world.Rng("combat", defender.Agent).NextDouble() < defence)
        {
            if (RunningOf(world, defender) is { } running) Body.Burst(BodyOf(world, defender), running);
            if (defender.Weapon is Gear weapon) Items.Use(weapon);
            Move(world, enc, defender, OnTheGrid(defender.Position.Move(attacker.Position.DirectionTo(defender.Position), 1.0f)));
            return new ActionResult(Dodged: defender.Weapon == null, Blocked: defender.Weapon != null);
        }
        var (amount, type) = Luck(blow, world.Rng("combat", attacker.Agent));
        amount *= AwarenessDamageFactor(defender.Awareness);
        var damage = Hurt(world, enc, defender, amount, type, StrikerOf(world, attacker), MakerOf(world, attacker), events);
        Engage(world, enc, defender);
        AfterHit(world, enc, attacker, defender, events);
        return new ActionResult(Hit: true, Damage: damage);
    }

    /// Being hurt costs boldness through the wound itself (HealthPenalty), not here.
    static void AfterHit(World world, Encounter enc, CombatUnit attacker, CombatUnit defender, List<WorldEvent> events)
    {
        ShiftBoldness(world, enc, attacker, BoldnessEvent.DealtDamage, defender);
        Sweep(world, enc, events, attacker.Agent);
    }

    internal static (double Amount, DamageType Type) Luck((double Amount, DamageType Type) blow, Rng rng) => (blow.Amount * (0.5 + rng.NextDouble()), blow.Type);

    /// As an average fresh member of its kind strikes it.
    internal static (double Amount, DamageType Type) AverageBlow(World world, CombatUnit attacker) =>
        attacker.Weapon is Gear g && Items.Def(g).Weapon is Weapon w ? Behind(world, attacker, w.Damage, TypeOf(w))
            : Behind(world, attacker, StatsOf(world, attacker).AttackDamage, StatsOf(world, attacker).AttackType);

    internal static (double Amount, DamageType Type) AverageThrow(World world, CombatUnit thrower, Weapon weapon) =>
        Behind(world, thrower, weapon.Thrown!.Damage, TypeOf(weapon));

    static (double Amount, DamageType Type) Behind(World world, CombatUnit attacker, double damage, DamageType type)
    {
        var body = BodyOf(world, attacker);
        var species = SpeciesOf(world, attacker);
        double strengthPct = SpeciesTable.StrengthPct(species, body);
        return (damage * (strengthPct / 2 + 0.5) * (0.7 + 0.3 * Body.Fitness(body, species)), type);
    }

    internal static DamageType TypeOf(Weapon weapon) => weapon.Class switch
    {
        WeaponClass.Blade => DamageType.Sharp,
        WeaponClass.Pierce => DamageType.Pierce,
        WeaponClass.Blunt or WeaponClass.Claw or WeaponClass.Unarmed => DamageType.Blunt,
    };

    /// Read as the blow lands, so a thrown weapon is named before it leaves the hand.
    static Cause StrikerOf(World world, CombatUnit attacker, string? thrown = null)
    {
        string who = Cause.Describe(world, attacker.Agent);
        string? with = thrown ?? (attacker.Weapon is { } w ? Items.Def(w).Name.ToLowerInvariant() : null);
        return new Cause(attacker.Agent, with == null ? who : $"{who}'s {with}");
    }

    /// Read as the blow lands, as StrikerOf is: what the wound shows of them.
    static WoundMaker MakerOf(World world, CombatUnit attacker) =>
        new(SpeciesOf(world, attacker), attacker.Weapon is { } w ? Items.Def(w).Tool : null);

    /// The body keeps who hurt it, so whatever it dies of later names them.
    static DamageResult Hurt(World world, Encounter enc, CombatUnit target, double amount, DamageType type, Cause by, WoundMaker maker,
        List<WorldEvent> events)
    {
        var body = BodyOf(world, target);
        body.WoundedBy = by;
        var hit = new DamageInfo(amount, type, BodyTarget.Random, by, maker);
        var result = Body.Damage(body, hit, world.Rng("body", target.Agent));
        events.Add(result.StampLanded(world.Minute, target.Agent, enc.Tile, hit));
        return result;
    }

    public static double AwarenessDamageFactor(Awareness a) => a == Awareness.Unaware ? 1.5 : 1.0;

    /// A blow from anyone but its own target lands unguarded.
    public static double DefenceChance(World world, Encounter enc, CombatUnit defender, CombatUnit attacker)
    {
        if (TargetOf(enc, defender) != attacker || defender.RunDown) return 0;
        double stance = StateOf(world, defender) switch
        {
            FighterState.GivingGround => GivingGroundDefenceFactor,
            FighterState.Standoff => 1.0,
            FighterState.Pressing => PressingDefenceFactor,
            FighterState.Unaware or FighterState.Wary or FighterState.Fleeing or FighterState.Gone or FighterState.Down => 0,
        };
        if (stance <= 0 || RunningOf(world, defender) is not { } running || !Body.CanBurst(BodyOf(world, defender), running)) return 0;
        return Math.Min(MaxDefencePct, DefenceBasePct * stance * running.SpeedPct);
    }

    const double DefenceBasePct = 0.6, GivingGroundDefenceFactor = 1.3, PressingDefenceFactor = 0.5, MaxDefencePct = 0.9;

    static ActionResult Shove(World world, Encounter enc, CombatUnit attacker, CombatUnit target)
    {
        Exert(world, attacker);
        var rng = world.Rng("combat", attacker.Agent);
        // Nothing behind a shove from a body that cannot stand to it; a body that cannot stand braces against nothing.
        if (RunningOf(world, attacker) is not { } pushing) return new ActionResult();
        var (chance, pushM) = RunningOf(world, target) is { } bracing
            ? ShoveOdds(BodyOf(world, attacker), pushing, BodyOf(world, target), bracing) : (MaxShovePct, MaxShoveM);
        if (StateOf(world, target) is FighterState.Standoff or FighterState.GivingGround) chance /= 2;
        if (rng.NextDouble() >= chance) return new ActionResult();
        Move(world, enc, target, OnTheGrid(target.Position.Move(attacker.Position.DirectionTo(target.Position), (float)pushM)));
        return new ActionResult(Hit: true);
    }

    public static (double Chance, double PushM) ShoveOdds(BodyState attacker, Running attackerRunning, BodyState target, Running targetRunning)
    {
        double ratio = attacker.WeightKg * attackerRunning.SpeedPct / (target.WeightKg * targetRunning.SpeedPct);
        return (Math.Min(MaxShovePct, 0.5 * ratio), Math.Min(MaxShoveM, 1.0 + 3 * ratio));
    }

    const double MaxShovePct = 0.95, MaxShoveM = 10;

    static void Intimidate(World world, Encounter enc, CombatUnit unit)
    {
        foreach (var enemy in Enemies(enc, unit).ToList()) ShiftBoldness(world, enc, enemy, BoldnessEvent.Intimidated, unit);
    }

    static void Flee(World world, Encounter enc, CombatUnit unit)
    {
        unit.InField = false;
        foreach (var ally in Allies(enc, unit).ToList()) ShiftBoldness(world, enc, ally, BoldnessEvent.AllyFled, unit);
    }

    static IEnumerable<CombatUnit> Hearers(World world, Encounter enc, CombatUnit caller) =>
        Allies(enc, caller).Where(u => !IsPlayer(u) && !StatsOf(world, u).IsAnimal);

    static void Signal(World world, Encounter enc, CombatUnit caller, bool retreat)
    {
        caller.LastSignalMinute = world.Minute;
        foreach (var ally in Hearers(world, enc, caller))
        {
            ally.BoldnessDelta -= ally.SignalDelta;
            ally.SignalDelta = retreat ? -0.75 : 0.25;
            ally.BoldnessDelta += ally.SignalDelta;
            ally.SignalExpiresMinute = world.Minute + SignalMinutes;
        }
    }

    static void Sweep(World world, Encounter enc, List<WorldEvent> events, AgentId? by)
    {
        foreach (var unit in Field(enc).Where(u => !Alive(world, u)).ToList())
        {
            foreach (var ally in Allies(enc, unit).ToList()) ShiftBoldness(world, enc, ally, BoldnessEvent.AllyKilled, unit);
            unit.InField = false;
            var agent = world.Agent(unit.Agent);
            var body = BodyOf(world, unit);
            if (StatsOf(world, unit).IsAnimal)
                events.Add(new Killed(world.Minute, unit.Agent, agent.Species, body.WeightKg, enc.Tile, body.WoundedBy?.Who ?? by));
            else
            {
                Body.MarkDead(body, world.Minute, Body.CauseOfDeath(body));
                if (!events.Any(e => e is Died d && d.Who == unit.Agent)) events.Add(new Died(world.Minute, unit.Agent, enc.Tile));
            }
        }
    }

    /// Any other action is as noticeable as a stalking step.
    public static double ExposureMeters(Cell before, Cell after) => before == after ? StalkStepMeters : before.DistanceTo(after);

    /// In the player's round keeping still is a choice: freezing shows a little, never nothing.
    static double ExposureMeters(CombatAction action, Cell before, Cell after) => action == CombatAction.Wait ? FrozenExposureMeters : ExposureMeters(before, after);

    public const double StalkStepMeters = 3.0;
    /// As noticeable as this many metres of stalking: a hunter keeping still, breathing and watching.
    public const double FrozenExposureMeters = 0.5;
    /// Metres of movement over which DetectionChance applies in full. Tuned: ~70% of stalks on a
    /// feeding animal reach 8 m, ~10% on an alert one.
    public const double DetectionReferenceMeters = 20.0;

    /// 100 m ~0%, 50 m ~20%, 30 m ~50%, 10 m ~90%, before awareness and skill.
    public static double DetectionChance(double distanceM, Awareness awareness, int huntingSkill = 0, int failedAttempts = 0)
    {
        double chance = Math.Pow(1.0 - distanceM / 100.0, 0.7);
        chance *= awareness switch { Awareness.Alert => 1.5, Awareness.Engaged => 2.0, Awareness.Unaware => 1.0 };
        chance -= huntingSkill * 0.05;
        chance += failedAttempts * 0.10;
        return Math.Clamp(chance, 0.05, 0.95);
    }

    /// A hazard spread over the approach, not a roll per step.
    public static double StepDetectionChance(double detectionChance, double metres) =>
        metres <= 0 ? 0 : 1 - Math.Pow(1 - Math.Clamp(detectionChance, 0, 0.99), metres / DetectionReferenceMeters);

    public static double ThrownAccuracy(double distanceM, double maxRangeM, double baseAccuracy, double targetKg, double manipulationPenalty = 0) =>
        ThrownOdds(distanceM, maxRangeM, baseAccuracy, targetKg, manipulationPenalty).TotalPct;

    public static Odds ThrownOdds(double distanceM, double maxRangeM, double baseAccuracy, double targetKg, double manipulationPenalty = 0)
    {
        if (distanceM > maxRangeM) return new Odds("Out of range", 0, [], MinPct: 0, MaxPct: 0);
        return new Odds("Weapon", baseAccuracy, Odds.Moving(
            OddsTerm.Scale("Distance", 1.0 - distanceM / maxRangeM),
            OddsTerm.Scale("Target size", TargetSizeFactor(targetKg)),
            OddsTerm.Add("Hands", -manipulationPenalty)), MinPct: 0.05, MaxPct: 0.95);
    }

    /// The target's cross-section against a person's: mass to the power two-thirds (Body.SizeFactor is its length,
    /// the cube root). 1 at a person's mass; a hare's about 0.13, a mammoth's about 17 (the throw's 95% holds it there).
    public static double TargetSizeFactor(double targetKg) => Math.Pow(targetKg / Body.BaselineWeightKg, 2.0 / 3);

    internal static double ExposedDetectionChance(World world, Encounter enc, CombatUnit mover, CombatUnit detector, int huntingSkill, double exposureMeters)
    {
        double chance = DetectionChance(mover.Position.DistanceTo(detector.Position), detector.Awareness, huntingSkill) * detector.DetectionFactor;
        // Cover: up to 30% less on ground with nowhere to see far (visibility 0) than on open ground (2).
        chance *= 1.0 - (1.0 - CoverVisibility(world, enc.Tile) / 2.0) * 0.3;
        return StepDetectionChance(Math.Clamp(chance, 0.05, 0.95), exposureMeters);
    }

    static double CoverVisibility(World world, TileId tile) => Map.Visibility(Map.Of(world), tile);

    internal static void RunDetection(World world, Encounter enc, CombatUnit mover, int huntingSkill, double exposureMeters)
    {
        // Seeing nothing calms a watcher less while the mover covers more ground than a stalking step.
        double fade = FadeAlertnessDelta * Math.Min(1, StalkStepMeters / Math.Max(exposureMeters, 1e-9));
        foreach (var enemy in Enemies(enc, mover).Where(e => !IsAware(e.State)).ToList())
            Alert(world, enc, enemy, world.Rng("combat", enemy.Agent).NextDouble() < ExposedDetectionChance(world, enc, mover, enemy, huntingSkill, exposureMeters)
                ? NoticeAlertnessDelta : -fade);
    }
}
