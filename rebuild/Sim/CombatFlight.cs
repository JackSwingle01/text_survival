namespace Survival;

/// Seconds and PursuerMetres are when and how far the catch would come, or the chase limit if it never would.
public sealed record CatchOdds(double Pct, double Seconds, double PursuerMetres);

/// Flight is a closed-form chase, resolved at once and rolled once: the spread in speed turns the gain into odds.
public static partial class Combat
{
    const double SpeedSpreadSd = 0.08;
    const double GoneAtOncePct = 0.05, AiChasesFromPct = 0.25, PersonRunsBelowPct = 0.5;
    const double ContactM = 1;
    const double MetresPerTile = 100;
    const int MaxFlightTiles = 5;
    public const double BreakOffM = 30;

    static double Sprint(World world, CombatUnit u, double seconds) => RunningOf(world, u) is not { } running ? 0
        : double.IsPositiveInfinity(seconds) ? Body.SprintUntilSpent(BodyOf(world, u), running) : Body.Sprint(BodyOf(world, u), running, seconds);

    /// Checked every second, because speeds fall smoothly as each reserve drains and the best moment can
    /// fall anywhere up to the chase limit.
    public static CatchOdds CatchOdds(World world, CombatUnit pursuer, CombatUnit fleer)
    {
        double limit = StatsOf(world, pursuer).ChaseLimitSeconds;
        if (RunningOf(world, pursuer) is not { } rp) return new CatchOdds(0, limit, 0);
        var (bp, bf, rf) = (BodyOf(world, pursuer), BodyOf(world, fleer), RunningOf(world, fleer));
        double need = pursuer.Position.DistanceTo(fleer.Position) - ContactM;
        double best = 0, closes = double.NaN;
        for (int t = 1; t <= Math.Ceiling(limit); t++)
        {
            double seconds = Math.Min(t, limit);
            double dp = Body.SprintPlan(bp, rp, seconds).Metres, df = rf is { } r ? Body.SprintPlan(bf, r, seconds).Metres : 0;
            double gain = dp - df - need, spread = SpeedSpreadSd * Math.Sqrt(dp * dp + df * df);
            best = Math.Max(best, spread <= 0 ? (gain >= 0 ? 1 : 0) : NormalCdf(gain / spread));
            if (double.IsNaN(closes) && gain >= 0) closes = seconds;
        }
        double when = double.IsNaN(closes) ? limit : closes;
        return new CatchOdds(best, when, Body.SprintPlan(bp, rp, when).Metres);
    }

    static List<CombatUnit> Pursuers(World world, Encounter enc, CombatUnit fleer) =>
        Enemies(enc, fleer).Where(e => StateOf(world, e) == FighterState.Pressing && TargetOf(enc, e) == fleer && RunningOf(world, e) != null).ToList();

    static double BestCatchPct(World world, Encounter enc, CombatUnit fleer) =>
        Pursuers(world, enc, fleer).Select(p => CatchOdds(world, p, fleer).Pct).DefaultIfEmpty(0).Max();

    /// Predators facing it update first, so a wolf standing off can be set running by the turn to run.
    static void Flight(World world, Encounter enc, CombatUnit fleer, List<WorldEvent> events)
    {
        if (RunningOf(world, fleer) == null) return;
        Enter(world, enc, fleer, FighterState.Fleeing);
        foreach (var e in Enemies(enc, fleer).Where(e => !IsPlayer(e) && TargetOf(enc, e) == fleer).ToList()) UpdateState(world, enc, e);
        var odds = Pursuers(world, enc, fleer).Select(p => (Pursuer: p, Odds: CatchOdds(world, p, fleer))).ToList();
        if (odds.All(o => o.Odds.Pct < GoneAtOncePct)) { GetAway(world, enc, fleer); return; }
        var chasers = odds.Where(o => !IsPlayer(o.Pursuer) && o.Odds.Pct >= AiChasesFromPct).ToList();
        if (chasers.Count > 0)
        {
            Chase(world, enc, fleer, chasers);
            return;
        }
        if (odds.Any(o => IsPlayer(o.Pursuer) && o.Odds.Pct >= GoneAtOncePct))
        {
            enc.PendingFlight = enc.Units.IndexOf(fleer);
            return;
        }
        GetAway(world, enc, fleer);
    }

    /// Rolled once for all chasers together; the first to close the gap catches, and every chaser stopped then.
    static void Chase(World world, Encounter enc, CombatUnit fleer, List<(CombatUnit Pursuer, CatchOdds Odds)> chasers)
    {
        double any = 1 - chasers.Aggregate(1.0, (miss, c) => miss * (1 - c.Odds.Pct));
        bool caught = world.Rng("flight", fleer.Agent).NextDouble() < any;
        if (caught)
        {
            var (catcher, odds) = chasers.OrderBy(c => c.Odds.Seconds).ThenByDescending(c => c.Odds.Pct).ThenBy(c => enc.Units.IndexOf(c.Pursuer)).First();
            foreach (var (c, _) in chasers) Sprint(world, c, odds.Seconds);
            Sprint(world, fleer, odds.Seconds);
            catcher.Position = ResolveDestination(world, enc, fleer.Position.Toward(catcher.Position, 1), catcher);
            fleer.RunDown = true;
            ChargeChase(enc, odds.Seconds);
            return;
        }
        var heading = HeadingAway(enc, fleer);
        double longest = chasers.Max(c => StatsOf(world, c.Pursuer).ChaseLimitSeconds);
        foreach (var (c, _) in chasers)
            Gone(world, enc, c, heading, Sprint(world, c, StatsOf(world, c).ChaseLimitSeconds), chasing: true);
        Gone(world, enc, fleer, heading, Sprint(world, fleer, longest));
        ChargeChase(enc, longest);
    }

    /// A chase within the round it began in is part of that round.
    static void ChargeChase(Encounter enc, double seconds) => enc.Rounds += Math.Max(0, (int)Math.Ceiling(seconds / 60) - 1);

    static void GetAway(World world, Encounter enc, CombatUnit fleer)
    {
        double metres = Sprint(world, fleer, double.PositiveInfinity);
        Gone(world, enc, fleer, HeadingAway(enc, fleer), metres);
        enc.PendingFlight = null;
    }

    /// A chaser left after its quarry: its side does not lose heart over it, nor does it count as fleeing.
    static void Gone(World world, Encounter enc, CombatUnit u, Direction heading, double metres, bool chasing = false)
    {
        u.FledHeading = heading;
        u.FledTiles = Math.Min(MaxFlightTiles, (int)Math.Round(metres / MetresPerTile));
        u.LeftChasing = chasing;
        if (chasing) u.InField = false;
        else Flee(world, enc, u);
    }

    static Direction HeadingAway(Encounter enc, CombatUnit fleer)
    {
        var enemies = Enemies(enc, fleer).ToList();
        double dx = enemies.Count == 0 ? 0 : fleer.Position.X - enemies.Average(e => e.Position.X);
        double dy = enemies.Count == 0 ? 1 : fleer.Position.Y - enemies.Average(e => e.Position.Y);
        return Math.Abs(dx) > Math.Abs(dy) ? (dx >= 0 ? Direction.East : Direction.West) : (dy >= 0 ? Direction.North : Direction.South);
    }

    static void PlayerChase(World world, Encounter enc, CombatUnit me)
    {
        var fleer = enc.Units[enc.PendingFlight!.Value];
        enc.PendingFlight = null;
        Chase(world, enc, fleer, [(me, CatchOdds(world, me, fleer))]);
    }

    static void LetGo(World world, Encounter enc)
    {
        if (enc.PendingFlight is not int i) return;
        enc.PendingFlight = null;
        if (enc.Units[i].InField) GetAway(world, enc, enc.Units[i]);
    }

    public static (CombatUnit Fleer, CatchOdds Odds)? ChaseOffer(World world, Encounter enc, CombatUnit me) =>
        enc.PendingFlight is int i && enc.Units[i] is { InField: true } fleer ? (fleer, CatchOdds(world, me, fleer)) : null;

    /// Only once the other side knows the fight is on: a hunter 34 m from a herd unaware of it is stalking.
    static void BreakOffs(World world, Encounter enc)
    {
        foreach (var u in Field(enc).ToList())
        {
            var enemies = Enemies(enc, u).ToList();
            if (StateOf(world, u) is FighterState.Standoff or FighterState.GivingGround
                && enemies.Any(e => IsAware(StateOf(world, e))) && enemies.All(e => e.Position.DistanceTo(u.Position) >= BreakOffM))
                Gone(world, enc, u, HeadingAway(enc, u), 0);
        }
    }

    /// Each tile goes through Tracks.RecordMove, the one seam for a crossing.
    static void Drift(World world, AgentId id, Direction heading, int tiles)
    {
        var agent = world.Agent(id);
        var m = Map.Of(world);
        if (tiles > 0) agent.Crossing = null;
        for (int i = 0; i < tiles; i++)
        {
            var open = AheadThenLeftThenRight(heading)
                .Select(d => Map.Step(agent.Tile, d)).Where(n => m.InBounds(n) && Traversal.Blocked(world, agent, agent.Tile, n) == null).Cast<TileId?>().FirstOrDefault();
            if (open is not TileId next) return;
            Tracks.RecordMove(world, agent, agent.Tile, next);
            agent.Tile = next;
        }
    }

    static Direction[] AheadThenLeftThenRight(Direction heading) =>
        [heading, (Direction)(((int)heading + 3) % 4), (Direction)(((int)heading + 1) % 4)];

    /// Abramowitz and Stegun 7.1.26, error under 1.5e-7.
    static double NormalCdf(double z)
    {
        double x = Math.Abs(z) / Math.Sqrt(2);
        double t = 1 / (1 + 0.3275911 * x);
        double erf = 1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x);
        return z >= 0 ? 0.5 * (1 + erf) : 0.5 * (1 - erf);
    }
}
