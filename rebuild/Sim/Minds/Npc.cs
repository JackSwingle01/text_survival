using static Survival.Priorities;

namespace Survival;

/// People: who is put in the world, the fat a body is used to, when one stops for its company, and what it can spare.
public static class Npc
{
    const double CompanionOpinion = 0.8;
    public const double TargetFatHalfLifeDays = 3;
    /// What a Want keeps at camp, on the pile or carried: about two days for one person.
    public const double WaterStockL = 6, FoodStockKcal = 4000;

    /// The one who made it through the crossing with the player: a person at the player's camp, living from its fire and pile.
    public static AgentId Companion(World world)
    {
        var camp = Map.Of(world).Camp;
        var id = Spawn(world, camp, camp);
        Opinion.Set(world.Agent(id), world.Agent(AgentId.Player), CompanionOpinion);
        return id;
    }

    public static AgentId Spawn(World world, TileId tile, TileId? camp = null)
    {
        var id = new AgentId(world.NextAgentId++);
        if (world.Agents.ContainsKey(id)) throw new InvalidOperationException($"Agent id {id} is already taken");
        var pack = Items.StartingPack();
        pack.Gear.Add(Items.Make("ground_stone_axe"));
        pack.Gear.Add(Items.Make("flint_knife"));
        var mind = new Mind { Pack = pack, Camp = camp ?? tile, Memory = new Memory() };
        var body = SpeciesTable.NewBody(Species.Human, world.Birth("person", id));
        world.Agents[id] = new Agent { Id = id, Tile = tile, Mind = mind, Members = [body] };
        mind.TargetFatKg = Math.Clamp(body.FatKg, FatFloorKg(body), Body.BaselineFatPct * body.WeightKg);
        return id;
    }

    /// An average of the body's fat over TargetFatHalfLifeDays, between the floor and the baseline: one minute's step.
    public static void AdaptTargetFat(Mind mind, BodyState body)
    {
        double keep = Math.Pow(0.5, 1 / (TargetFatHalfLifeDays * 1440));
        mind.TargetFatKg = Math.Clamp(body.FatKg + (mind.TargetFatKg - body.FatKg) * keep, FatFloorKg(body), Body.BaselineFatPct * body.WeightKg);
    }

    /// Company it keeps with set out from its tile for beyond its spread, and it is not under way, on a plan at Need, asleep where
    /// it dropped, nor at a meal it would not leave for its kin, as Deciding.Follow holds it.
    public static bool StopsForCompany(World world, Agent agent, Activity doing) =>
        doing is not Travel && agent.Mind.Plan is not { Priority: >= Priority.Need } && !Body.IsAsleep(agent.Body)
        && (agent.Mind.TravellingWith != null || SpeciesTable.Of(agent.Species).Cohesion > 0 && !Deciding.AtAMeal(agent.Mind))
        && Company.SettingOut(world, agent) is { } lead && MapGen.Chebyshev(Company.Headed(lead), agent.Tile) > Company.SpreadTiles(agent);

    /// What it hands over when asked for water (litres) or food (kcal): its pack beyond its camp stock, the least dense food first
    /// (its kit keeps the densest). A piece larger than was asked goes when it is within what it can spare.
    public static List<(Resource Resource, double Kg)> Spares(World world, Agent agent, Stat stat, double amount)
    {
        var mind = agent.Mind;
        var stock = stat switch
        {
            Stat.Water => Deciding.WaterStock,
            Stat.Food => Deciding.FoodStock,
            Stat.Warmth or Stat.Rest or Stat.Dirty or Stat.Health => throw new ArgumentOutOfRangeException(nameof(stat), stat, "Only water and food are asked for"),
        };
        double spare = -new Deciding(world, agent, []).StockShort(stock), asked = Math.Min(amount, spare);
        var spares = new List<(Resource, double)>();
        foreach (var r in stock.AnyOf.Where(r => stock.PerKg(r) > 0).OrderBy(stock.PerKg).ThenBy(r => r))
        {
            if (asked <= 0) break;
            double perKg = stock.PerKg(r);
            double kg = Items.IsDiscrete(r) ? WholePiecesKg(mind.Pack, r, asked / perKg, spare / perKg) : Math.Min(Items.Have(mind.Pack, r), asked / perKg);
            if (kg <= 0) continue;
            spares.Add((r, kg));
            asked -= kg * perKg;
            spare -= kg * perKg;
        }
        return spares;
    }

    public static double StockHeld(Inventory pack, Stat stat)
    {
        var stock = stat == Stat.Water ? Deciding.WaterStock : stat == Stat.Food ? Deciding.FoodStock
            : throw new ArgumentOutOfRangeException(nameof(stat), stat, "Only water and food are held as stock");
        return stock.AnyOf.Sum(r => Items.Have(pack, r) * stock.PerKg(r));
    }

    static double WholePiecesKg(Inventory pack, Resource r, double kg, double mostKg)
    {
        double load = 0;
        foreach (var piece in Items.PiecesOf(pack, r))
        {
            if (load + piece.Kg > (load == 0 ? mostKg : kg)) break;
            load += piece.Kg;
        }
        return load;
    }
}
