using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    /// Out of its hours, sleep owed; at camp by its fire where there is one. Away, the planner weighs camp against here: a
    /// body that lives the full body (its warmth) sleeps out only when it cannot walk back; others sleep where they stand
    /// at a share (Fauna.RestPerMinute).
    Pursuit ForRest(Priority priority)
    {
        if (priority == Priority.Want && Fauna.ActiveNow(world, agent.Species)) return default;
        if (!AtFireSite)
        {
            bool full = Sim.LivesTheFullBody(agent.Species);
            double walk = full ? ToSite(Camp).MinutesTo(Here, double.PositiveInfinity) : 0;
            bool canWalk = CanMove && priority < Priority.Critical && Body.SleepDebtMinutes + walk + WalkReserveMinutes < SleepDebt.CollapseOnsetMinutes(Stats);
            bool hereServes = !canWalk || !full;
            if (full) FromHere();
            Source Rest(TileId t) => new(Fauna.RestPerMinute(agent, t) * Survival.Body.CoughSleepPct(Body));
            var ask = Ask(Goal.Rest, priority, Body.SleepDebtMinutes);
            var plan = Planner.Choose(world, Id, View, ask, t => t == Camp || t == Here && hereServes ? Rest(t) : null, routeAway: CanMove && Camp != Here, only: Camp);
            if (plan.At == Camp && WalkTo(Camp) is { } home) return home with { ForecastMinutes = full ? walk : plan.Minutes, At = Camp };
            return SleepHere() is { } there ? there : Pursuit.Cannot("sleep here, too cold with no fire");
        }
        if (Hands && LightOrTend(HoursToDaylight()) is { } fire) return fire;
        return SleepHere() is { } sleep ? sleep : Pursuit.Cannot("sleep, too cold with no fire");
    }

    /// As long as the fire or the cold allows; a body whose warmth is not lived, on a Rest step until repaid or its hours begin.
    Next? SleepHere()
    {
        if ((mind.Choice as Sleep ?? Allowed<Sleep>()) is not { } sleep) return null;
        if (!Sim.LivesTheFullBody(agent.Species))
        {
            int owed = (int)Math.Min(int.MaxValue / 4, Body.SleepDebtMinutes / Math.Max(1e-6, Fauna.RestPerMinute(agent, Here)));
            int least = Fauna.ActiveNow(world, agent.Species) ? MinSleepMinutes : LyingUpMinutes;
            int minutes = Math.Min(Math.Max(owed, least), Fauna.MinutesUntilActive(world, agent.Species, MaxSleepMinutes));
            return new(sleep, minutes, owed, Here, Steps: [new PlanStep(StepVerb.Rest, Here, WorkMinutes: owed)]);
        }
        if (BurningHere)
        {
            int minutes = Math.Clamp((int)(FireHereHours * 60) - WakeBeforeOutMinutes, MinSleepMinutes, MaxSleepMinutes);
            return new(sleep, minutes, minutes);
        }
        for (int minutes = MaxSleepMinutes; minutes >= MinSleepMinutes; minutes /= 2)
            if (CoreAfterF([(Activities.HoldOf<Sleep>(), Here, minutes)]) > HypothermiaCoreF + ColdSleepBufferF) return new(sleep, minutes, minutes);
        return null;
    }
}
