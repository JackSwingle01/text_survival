using static Survival.Priorities;

namespace Survival;

/// EXPERIMENT, never to merge: how the ladder picks among Wants. Ladder: today's strict order.
/// Uniform: each Want with a step equally likely. Deficit: weighted by how far through its Want band each stat is.
internal enum WantLottery { Ladder, Uniform, Deficit }

internal sealed partial class Deciding
{
    /// Read once per process: WANT_LOTTERY=uniform|deficit, anything else the ladder.
    internal static readonly WantLottery Lottery = (Environment.GetEnvironmentVariable("WANT_LOTTERY") ?? "").ToLowerInvariant() switch
    {
        "uniform" => WantLottery.Uniform,
        "deficit" => WantLottery.Deficit,
        _ => WantLottery.Ladder,
    };

    /// Every Want's weight is at least this, so a Want just over its line still has a chance.
    internal static readonly long[] DrawSizes = new long[6];

    const double LeastWantWeight = 0.05;

    /// The Wants with a step, drawn from on the agent's own stream; null when none has one.
    (Goal Goal, Priority Priority, Next Step)? DrawAWant(IEnumerable<(Goal Goal, Priority Priority)> wants)
    {
        var drawn = new List<(Goal Goal, Priority Priority, Next Step, double Weight)>();
        foreach (var (goal, priority) in wants)
            if (PlanFor(goal, priority).Step is { } step)
                drawn.Add((goal, priority, step, Lottery == WantLottery.Uniform ? 1 : Math.Max(LeastWantWeight, WantDeficit(goal))));
        System.Threading.Interlocked.Increment(ref DrawSizes[Math.Min(drawn.Count, DrawSizes.Length - 1)]);
        if (drawn.Count == 0) return null;
        if (drawn.Count == 1) return (drawn[0].Goal, drawn[0].Priority, drawn[0].Step);
        double roll = world.Rng("want", Id).NextDouble() * drawn.Sum(d => d.Weight);
        foreach (var d in drawn)
        {
            roll -= d.Weight;
            if (roll < 0) return (d.Goal, d.Priority, d.Step);
        }
        return (drawn[^1].Goal, drawn[^1].Priority, drawn[^1].Step);
    }

    /// 0 at the line where the goal stops being a Want, 1 at the line where it turns Need, or at its worst for a stat never Need:
    /// the share of its Want band the stat has fallen through, so the stats weigh alike.
    double WantDeficit(Goal goal) => Math.Clamp(goal switch
    {
        Goal.Warmth => WarmthDeficit(),
        Goal.Water => WaterDeficit(),
        Goal.Food => FoodDeficit(),
        Goal.Rest => (Body.SleepDebtMinutes - SleepDebt.WakingDayMinutes(Stats)) / (SleepDebt.OnsetMinutes(Stats) - SleepDebt.WakingDayMinutes(Stats)),
        Goal.Dirty => (Effects.Severity(Body, EffectKind.Dirty) - WashWantedDirtyPct) / (1 - WashWantedDirtyPct),
        Goal.Company => (CompanyWantPct - Body.CompanyPct) / (CompanyWantPct - CompanyNeedPct),
        Goal.Health => Math.Max((1 - Survival.Body.Vitality(Body)) / (1 - HealthNeedVitalityPct),
            (1 - Survival.Body.LowestBloodPct(Body)) / (1 - HealthNeedBloodPct)),
        Goal.Kit => KitDeficit(),
        _ => 0.5,
    }, 0, 1);

    /// Fire hours short of tonight plus the spare, over the spare: 1 at tonight's bare need.
    double WarmthDeficit()
    {
        var site = FireSite;
        double fireHours = NoCampTonight ? 0 : RememberedLeftAt(site) + ForecastAt(site, 0).Hours, tonightHours = TonightHours() - NightSlackHours;
        return (tonightHours + SpareFireHours - fireHours) / SpareFireHours;
    }

    /// The day's loss still to come past the Need line, over that loss; a camp stock short, by its share short.
    double WaterDeficit()
    {
        if (BodyWants.Stats.Water == Priority.None) return StockShort(WaterStock) / WaterStock.Amount;
        double dayLossPct = Survival.Body.BaseWaterLossMlPerDay * Weather.MinutesUntilDark(world, world.Minute) / 60.0 / 24 / Survival.Body.MaxHydrationMl;
        return dayLossPct <= 0 ? 1 : (WaterNeedPct + dayLossPct - Body.HydrationPct) / dayLossPct;
    }

    /// Food is never satisfied, so its line is the fat target and a full stomach: the worse of the fat short of its Need line
    /// and the stomach emptied towards hunger.
    double FoodDeficit()
    {
        double scale = Body.WeightKg / Survival.Body.BaselineWeightKg, shortfallKg = mind.FatUsedToKg(Body, Kind) - Body.FatKg;
        double fat = shortfallKg / (WantedShortfallKcal / Survival.Body.KcalPerKgFat * scale);
        double stomach = (1 - Body.CaloriesPct) / (1 - Deprivations.HungerOnsetPct);
        return Math.Max(fat, stomach);
    }

    double KitDeficit()
    {
        var kinds = Sharpening.Result.Repair!.Kinds;
        var dull = Making.Held(agent, pack).Where(g => kinds.Contains(g.Kind)).Select(Items.ConditionPct).DefaultIfEmpty(SharpenAtPct).Min();
        return (SharpenAtPct - dull) / SharpenAtPct;
    }
}
