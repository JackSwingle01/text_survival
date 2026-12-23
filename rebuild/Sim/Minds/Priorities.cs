namespace Survival;

/// Least urgent first: a later priority outranks an earlier one (GLOSSARY: Priority). None: nothing to do, not even topping up.
public enum Priority { None, Want, Need, Critical }

/// seeingTo is the caller's hysteresis, a mind's and not the player's: Need until back over the satisfied line (decision record 2026-11-21-stat-tiers).
public static class Priorities
{
    public const double HypothermiaCoreF = Body.HypothermiaThresholdF, WarmNeedCoreF = 97.5, WarmAgainCoreF = 97.8;
    public const double WaterCriticalPct = 0.15, WaterNeedPct = 0.5, WaterAgainPct = 0.9;
    public const double FatFloorPct = 0.10; // below it the body pays for leanness (Body.Speed, Body.ColdResistance)
    public const double StarvingMuscleOfFreshPct = Body.LethalMuscleOfFreshPct + 0.1;
    public const double WantedShortfallKcal = 0.3 * Body.PhysicalKcalPerKgFat, SatisfiedShortfallKcal = 0.1 * Body.PhysicalKcalPerKgFat;
    public const double SpareFireHours = 12;

    /// The body first: fire the person can have (Fire.Forecast's hours, not raw wood) short of tonight is a Want until the light left is
    /// no more than gathering the shortfall takes; then Need, held while a plan at Need sees to it (needHeld). Beyond tonight: the fuel store.
    public static Priority WarmthPriority(double coreAtFireF, bool seeingTo, double usableFireHours, double tonightHours, double lightLeftMinutes, double gatheringMinutes,
        bool needHeld = false)
    {
        var core = CorePriority(coreAtFireF, seeingTo);
        if (core > Priority.None) return core;
        if (usableFireHours < tonightHours && (needHeld || lightLeftMinutes <= gatheringMinutes)) return Priority.Need;
        return usableFireHours < tonightHours ? Priority.Want : Priority.None;
    }

    public const double HealthCriticalBloodPct = 0.6, HealthNeedBloodPct = 0.8, HealthCriticalVitalityPct = 0.3, HealthNeedVitalityPct = 0.6;

    /// Bleeding by where it will leave the blood (Body.LowestBloodPct): a deep cut is Critical while the blood is still full.
    public static Priority HealthPriority(BodyState body)
    {
        double bloodPct = Body.LowestBloodPct(body), vitality = Body.Vitality(body);
        if (bloodPct <= HealthCriticalBloodPct || vitality <= HealthCriticalVitalityPct) return Priority.Critical;
        if (Bleeding.IsBleeding(body) || bloodPct < HealthNeedBloodPct || vitality < HealthNeedVitalityPct
            || Infection.Festers(body) || Effects.Has(body, EffectKind.Fever)) return Priority.Need;
        return Body.IsMended(body) ? Priority.None : Priority.Want;
    }

    public static Priority CorePriority(double coreF, bool seeingTo) =>
        coreF <= HypothermiaCoreF ? Priority.Critical
        : coreF < WarmNeedCoreF || seeingTo && coreF < WarmAgainCoreF ? Priority.Need
        : Priority.None;

    /// A Want while the day's loss still to come (the light left) would take it to Need: none at night, so no sleeper wakes to top up.
    public static Priority WaterPriority(double hydrationPct, bool seeingTo, double lightLeftHours)
    {
        if (hydrationPct <= WaterCriticalPct) return Priority.Critical;
        if (hydrationPct < WaterNeedPct || seeingTo && hydrationPct < WaterAgainPct) return Priority.Need;
        double dayLossPct = Body.BaseWaterLossMlPerDay * lightLeftHours / 24 / Body.MaxHydrationMl;
        return hydrationPct - dayLossPct < WaterNeedPct ? Priority.Want : Priority.None;
    }

    public const double FedPct = 0.8;

    /// By its own build (targetFatKg), a person's lines scaled to its weight; Need, not Critical, under the floor (weeks of reserve); a Want until sated.
    public static Priority FoodPriority(BodyState body, Species species, double targetFatKg, bool seeingTo)
    {
        if (Starving(body, species)) return Priority.Critical;
        double scale = body.WeightKg / Body.BaselineWeightKg, shortfallKg = targetFatKg - body.FatKg;
        if (body.FatKg < FatFloorKg(body, species) || shortfallKg >= WantedShortfallKcal / Body.KcalPerKgFat * scale || body.CaloriesPct < Deprivations.HungerOnsetPct)
            return Priority.Need;
        if (seeingTo && (shortfallKg > SatisfiedShortfallKcal / Body.KcalPerKgFat * scale || body.CaloriesPct < FedPct)) return Priority.Need;
        return shortfallKg > 0 || body.CaloriesPct < FedPct ? Priority.Want : Priority.None;
    }

    public static Priority FoodPriority(Agent agent, bool seeingTo) =>
        FoodPriority(agent.Body, agent.Species, agent.Mind.FatUsedToKg(agent.Body, agent.Species), seeingTo);

    /// The sleep debt rest turns to this priority at, for anyone not already seeing to it.
    public static double RestLineMinutes(SpeciesStats species, Priority priority) => priority switch
    {
        Priority.None => 0,
        Priority.Want => SleepDebt.WakingDayMinutes(species),
        Priority.Need => SleepDebt.OnsetMinutes(species),
        Priority.Critical => SleepDebt.CollapseOnsetMinutes(species),
    };

    public static Priority RestPriority(SpeciesStats species, double debtMinutes, bool seeingTo) =>
        debtMinutes >= RestLineMinutes(species, Priority.Critical) ? Priority.Critical
        : debtMinutes >= RestLineMinutes(species, Priority.Need) || seeingTo && debtMinutes > SleepDebt.SeenToFloorMinutes(species) ? Priority.Need
        : debtMinutes >= RestLineMinutes(species, Priority.Want) || seeingTo && debtMinutes > 0 ? Priority.Want : Priority.None;

    public const double StockWantedPct = 0.5;

    /// A camp's store is a Want below its lower line, StockWantedPct of its top-up line; seen to, until full.
    public static Priority StockPriority(double heldUnits, double topUpUnits, bool seeingTo) =>
        heldUnits < StockWantedPct * topUpUnits || seeingTo && heldUnits < topUpUnits - 1e-6 ? Priority.Want : Priority.None;

    public const double WashWantedDirtyPct = 0.5;

    /// A Want above half Dirty, and never more: washing waits on every other stat.
    public static Priority DirtyPriority(double dirtySeverity) => dirtySeverity > WashWantedDirtyPct ? Priority.Want : Priority.None;

    public const double CompanyWantPct = 0.5, CompanyNeedPct = 0.25, CompanyHeldToPct = 0.75;

    /// Held short of full, so it never crowds out the rest; a met Need gives way to the Want. Never Critical: alone kills no one.
    public static Priority CompanyPriority(double companyPct, bool seeingTo)
    {
        if (companyPct < CompanyNeedPct) return Priority.Need;
        return companyPct < CompanyWantPct || seeingTo && companyPct < CompanyHeldToPct ? Priority.Want : Priority.None;
    }

    /// Nothing in the stomach, and the muscle wasted to about a week short of where hunger harms the heart (Body.LethalMuscleOfFreshPct).
    public static bool Starving(BodyState body, Species species) => Body.StarvedBelow(body, species, StarvingMuscleOfFreshPct);

    public static double FatFloorKg(BodyState body) => FatFloorPct * body.WeightKg;

    public static double FatFloorKg(BodyState body, Species species) => FatFloorPct / Body.BaselineFatPct * SpeciesTable.Of(species).FatPct * body.WeightKg;

    /// GLOSSARY: Ladder.
    public static readonly GoalKind[] Ladder = [GoalKind.Health, GoalKind.Warmth, GoalKind.Water, GoalKind.Rest, GoalKind.Food, GoalKind.Company,
        GoalKind.Dirty, GoalKind.Store, GoalKind.Make, GoalKind.Explore, GoalKind.Upkeep, GoalKind.March];

    /// The Want pick's odds for an agent's own goal against one of weight 1: provisioning comes oftener than long work.
    public static double WantWeight(Goal goal) => goal.Kind switch
    {
        GoalKind.Water or GoalKind.Food => ProvisionWantWeight,
        GoalKind.Store => goal.Store is StoreKind.Water or StoreKind.Food or StoreKind.Fuel ? ProvisionWantWeight : 1,
        GoalKind.Upkeep => UpkeepWantWeight,
        GoalKind.Warmth or GoalKind.Rest or GoalKind.Dirty or GoalKind.Health or GoalKind.Company or GoalKind.Make or GoalKind.Explore or GoalKind.March or GoalKind.Kit => 1,
    };

    const double ProvisionWantWeight = 2, UpkeepWantWeight = 0.5;

    public static bool Displaces(Goal goal, Priority priority, Plan plan) => priority > plan.Priority && (goal != plan.Goal || plan.Priority == Priority.None)
        || goal.Asked && !plan.Goal.Asked && priority == Priority.Want && plan.Priority == Priority.Want;

    /// The one ladder players and NPCs read, off the body alone (warmth by the core: the fire's fuel is the player's own alert).
    public static StatPriorities OfBody(BodyState body, Species kind, double targetFatKg, World world, Func<Stat, bool>? seeingTo = null)
    {
        bool seeing(Stat s) => seeingTo?.Invoke(s) ?? false;
        return new StatPriorities(
            CorePriority(body.CoreTempF, seeing(Stat.Warmth)),
            WaterPriority(body.HydrationPct, seeing(Stat.Water), Weather.MinutesUntilDark(world, world.Minute) / 60.0),
            FoodPriority(body, kind, targetFatKg, seeing(Stat.Food)),
            RestPriority(SpeciesTable.Of(kind), body.SleepDebtMinutes, seeing(Stat.Rest)),
            DirtyPriority(Effects.Severity(body, EffectKind.Dirty)),
            HealthPriority(body),
            CompanyPriority(body.CompanyPct, seeing(Stat.Company)));
    }

    public static StatPriorities Of(World world, AgentId who)
    {
        var agent = world.Agent(who);
        return OfBody(agent.Body, agent.Species, agent.Mind.FatUsedToKg(agent.Body, agent.Species), world);
    }
}
