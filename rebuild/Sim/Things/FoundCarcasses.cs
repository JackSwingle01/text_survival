namespace Survival;

/// A discovery's carcass, dead of the cold, hunger, or a predator ranging near that could kill its kind, drawn as laid.
public static class FoundCarcasses
{
    /// Stream seeds the body; the cause draws from its own, so the body is the same whatever killed it.
    public static Carcass Lay(World world, TileId tile, Species animal, double eatenPct, string stream)
    {
        var body = SpeciesTable.NewBody(animal, Rng.ForSystem(world.Seed, stream));
        var rng = Rng.ForSystem(world.Seed, $"{stream} cause");
        Species[] killers = [.. Enum.GetValues<Species>().Where(k => CouldKill(k, animal) && Fauna.RangesNear(world, tile, k))];
        int pick = rng.NextInt(2 + killers.Length);
        if (pick >= 2) return Killed(world, tile, animal, body, killers[pick - 2], eatenPct, rng);
        if (pick == 1) Body.Starve(body, animal);
        var cause = pick == 1 ? Body.Starvation : Body.TheCold;
        Body.MarkDead(body, world.Minute, cause);
        return Combat.LeaveCarcass(world, tile, animal, body, cause);
    }

    static bool CouldKill(Species killer, Species animal) =>
        killer != animal && Fauna.IsPredator(killer) && Fauna.EatsMeat(killer)
        && (SpeciesTable.Of(animal).IsSmallGame || Content.Tables.KillChances.GetValueOrDefault(killer)?.ContainsKey(animal) == true);

    static Carcass Killed(World world, TileId tile, Species animal, BodyState body, Species killer, double eatenPct, Rng rng)
    {
        var stats = SpeciesTable.Of(killer);
        var by = new Cause(null, $"a {Names.Lower(Names.Of(killer))}");
        for (int bite = 0; bite < MaxBites && Body.IsAlive(body); bite++)
        {
            var target = bite % 2 == 0 ? BodyTarget.Head : BodyTarget.Chest;
            Body.Damage(body, new DamageInfo(stats.AttackDamage, stats.AttackType, target, by, new WoundMaker(killer)), rng);
        }
        Body.MarkDead(body, world.Minute, by);
        var c = Combat.LeaveCarcass(world, tile, animal, body, by);
        Carcasses.EatMeat(c, killer, eatenPct * Carcasses.MeatKg(c));
        return c;
    }

    const int MaxBites = 10;
}
