namespace Survival;

/// GLOSSARY: Stat. Within a priority they rank in the ladder's order (Priorities.Ladder).
public enum Stat { Warmth, Water, Food, Rest, Dirty, Health, Company, Job, Kit }

/// Least urgent first: a later priority outranks an earlier one (GLOSSARY: Priority). None: nothing to do, not even topping up.
public enum Priority { None, Want, Need, Critical }

public readonly record struct StatPriorities(Priority Warmth, Priority Water, Priority Food, Priority Rest, Priority Dirty = Priority.None, Priority Health = Priority.None,
    Priority Company = Priority.None, Priority Job = Priority.None, Priority Kit = Priority.None)
{
    public Priority this[Stat stat] => stat switch
    {
        Stat.Warmth => Warmth,
        Stat.Water => Water,
        Stat.Food => Food,
        Stat.Rest => Rest,
        Stat.Dirty => Dirty,
        Stat.Health => Health,
        Stat.Company => Company,
        Stat.Job => Job,
        Stat.Kit => Kit,
        _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, "Not a stat"),
    };

    public Priority Worst
    {
        get
        {
            var self = this;
            return Priorities.Ladder.Max(s => s == Stat.Job ? Priority.None : self[s]);
        }
    }
}

/// seeingTo is the caller's hysteresis: a mind holds a stat at Need until it is back over its satisfied line; the player has
/// none. Decision record 2026-11-21-stat-tiers.
public static class Priorities
{
    public const double HypothermiaCoreF = Body.HypothermiaThresholdF, WarmNeedCoreF = 97.5, WarmAgainCoreF = 97.8;
    public const double WaterCriticalPct = 0.15, WaterNeedPct = 0.5, WaterAgainPct = 0.9;
    public const double FatFloorPct = 0.10; // below it the body pays for leanness (Body.Speed, Body.ColdResistance)
    /// About a week of a person's starving before hunger harms the heart (Body.LethalMuscleOfFreshPct).
    public const double StarvingMuscleOfFreshPct = Body.LethalMuscleOfFreshPct + 0.1;
    public const double WantedShortfallKcal = 0.3 * Body.PhysicalKcalPerKgFat, SatisfiedShortfallKcal = 0.1 * Body.PhysicalKcalPerKgFat;
    public const double SpareFireHours = 12;

    /// The body first: a fire short of tonight is a camp stock, a Want, until the light left (lightLeftMinutes) is no more than
    /// gathering the shortfall takes (gatheringMinutes); then Need, held while a plan at Need sees to it (needHeld). usableFireHours is fire the person
    /// can have (Fire.Forecast's hours), not raw wood.
    public static Priority WarmthPriority(double coreAtFireF, bool seeingTo, double usableFireHours, double tonightHours, double lightLeftMinutes, double gatheringMinutes,
        bool needHeld = false)
    {
        var core = CorePriority(coreAtFireF, seeingTo);
        if (core > Priority.None) return core;
        if (usableFireHours < tonightHours && (needHeld || lightLeftMinutes <= gatheringMinutes)) return Priority.Need;
        return usableFireHours < tonightHours + SpareFireHours ? Priority.Want : Priority.None;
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

    /// By its own build (targetFatKg), a person's lines scaled to its weight; Need, not Critical, under the floor (weeks of reserve).
    public static Priority FoodPriority(BodyState body, Species species, double targetFatKg, bool seeingTo)
    {
        if (Starving(body, species)) return Priority.Critical;
        double scale = body.WeightKg / Body.BaselineWeightKg, shortfallKg = targetFatKg - body.FatKg;
        if (body.FatKg < FatFloorKg(body, species) || shortfallKg >= WantedShortfallKcal / Body.KcalPerKgFat * scale || body.CaloriesPct < Deprivations.HungerOnsetPct)
            return Priority.Need;
        return seeingTo && (shortfallKg > SatisfiedShortfallKcal / Body.KcalPerKgFat * scale || body.CaloriesPct < FedPct) ? Priority.Need : Priority.Want;
    }

    public static Priority FoodPriority(Agent agent, bool seeingTo) =>
        FoodPriority(agent.Body, agent.Species, agent.Mind.FatUsedToKg(agent.Body, agent.Species), seeingTo);

    public static Priority RestPriority(SpeciesStats species, double debtMinutes, bool seeingTo) =>
        debtMinutes >= SleepDebt.CollapseOnsetMinutes(species) ? Priority.Critical
        : debtMinutes >= SleepDebt.OnsetMinutes(species) || seeingTo && debtMinutes > SleepDebt.SeenToFloorMinutes(species) ? Priority.Need
        : debtMinutes >= SleepDebt.WakingDayMinutes(species) || seeingTo && debtMinutes > 0 ? Priority.Want : Priority.None;

    public const double WashWantedDirtyPct = 0.5;

    /// A Want above half Dirty, and never more: washing waits on every other stat.
    public static Priority DirtyPriority(double dirtySeverity) => dirtySeverity > WashWantedDirtyPct ? Priority.Want : Priority.None;

    public const double CompanyWantPct = 0.5, CompanyNeedPct = 0.25, CompanyHeldToPct = 0.75, StrongCohesion = 2;

    /// Held short of full, so it never crowds out the rest; a met Need gives way to the Want.
    public static Priority CompanyPriority(double companyPct, Species kind, bool seeingTo)
    {
        if (companyPct <= 0 && Fauna.IsPrey(kind) && SpeciesTable.Of(kind).Cohesion >= StrongCohesion) return Priority.Critical;
        if (companyPct < CompanyNeedPct) return Priority.Need;
        return companyPct < CompanyWantPct || seeingTo && companyPct < CompanyHeldToPct ? Priority.Want : Priority.None;
    }

    /// Nothing in the stomach, and the muscle wasted close to where hunger begins to kill.
    public static bool Starving(BodyState body, Species species) => Body.StarvedBelow(body, species, StarvingMuscleOfFreshPct);

    public static double FatFloorKg(BodyState body) => FatFloorPct * body.WeightKg;

    public static double FatFloorKg(BodyState body, Species species) => FatFloorPct / Body.BaselineFatPct * SpeciesTable.Of(species).FatPct * body.WeightKg;

    public static readonly Stat[] Ladder = [Stat.Kit, Stat.Health, Stat.Warmth, Stat.Water, Stat.Rest, Stat.Food, Stat.Company, Stat.Dirty, Stat.Job];

    /// A plan holds against a stat at its own priority, but the job holds against none: it is last at every tie.
    public static bool Displaces(Stat stat, Priority priority, Plan plan) =>
        stat != plan.Stat && (priority > plan.Priority || priority == plan.Priority && priority > Priority.None && plan.Stat == Stat.Job);

    /// The top-ranked stat at minimum or above (Outranks); null if none is.
    public static (Stat Stat, Priority Priority)? Top(StatPriorities priorities, Priority minimum)
    {
        (Stat, Priority)? top = null;
        foreach (var stat in Ladder)
            if (priorities[stat] >= minimum && (top is not var (s, p) || Outranks(stat, priorities[stat], s, p))) top = (stat, priorities[stat]);
        return top;
    }

    public static bool Outranks(Stat stat, Priority priority, Stat than, Priority thanPriority) => priority > thanPriority
        || priority == thanPriority && Array.IndexOf(Ladder, stat) < Array.IndexOf(Ladder, than);

    /// None ranks nowhere; place is the stat's position in the hierarchy (a fraction falls between two stats).
    public static double Rank(Priority priority, double place) => priority == Priority.None ? 0 : (int)priority * 10 - place;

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
            CompanyPriority(body.CompanyPct, kind, seeing(Stat.Company)));
    }

    public static StatPriorities Of(World world, AgentId who)
    {
        var agent = world.Agent(who);
        return OfBody(agent.Body, agent.Species, agent.Mind.FatUsedToKg(agent.Body, agent.Species), world);
    }
}
