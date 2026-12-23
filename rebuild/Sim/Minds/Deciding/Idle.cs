namespace Survival;

internal sealed partial class Deciding
{
    /// Each idle item's line: of Dirty, of sleep debt out of SleepDebt.FullMinutes, and of company short of full.
    const double IdleLinePct = 0.05;

    static readonly Goal[] IdleGoals = [Goal.Dirty, Goal.Kit, Goal.Rest, Goal.Company, Goal.Make, Goal.Explore, Goal.Food];

    /// GLOSSARY: Idle tier. An item with no step drops out and the draw is made again from the rest; none left, it waits on no plan.
    Next Idle()
    {
        if (!Fauna.ActiveNow(world, Kind))
            return IdleFor(Goal.Rest) is { } sleep ? Adopted(Goal.Rest, Priority.None, sleep) : Chose(Waiting(), null, "nothing else to do");
        var left = IdleGoals.ToList();
        while (left.Count > 0)
        {
            var goal = left[left.Count == 1 ? 0 : world.Rng("idle", Id).NextInt(left.Count)];
            if (IdleFor(goal) is { } step) return Adopted(goal, Priority.None, step);
            left.Remove(goal);
        }
        return Chose(Waiting(), null, "nothing else to do");
    }

    Next? IdleFor(Goal goal) => goal.Kind switch
    {
        GoalKind.Rest => Fauna.ActiveNow(world, Kind) ? Nap() : Asleep(),
        GoalKind.Dirty => Effects.Severity(Body, EffectKind.Dirty) > IdleLinePct ? WashHere() : null,
        GoalKind.Kit => Hands && AtCamp ? PackKit([]) : null,
        GoalKind.Company => 1 - Body.CompanyPct > IdleLinePct ? TalkHere() : null,
        GoalKind.Make => TakeOff(),
        GoalKind.Explore => ExploreALeg(),
        GoalKind.Food => Snack(),
        GoalKind.Warmth or GoalKind.Water or GoalKind.Health or GoalKind.Store or GoalKind.Upkeep or GoalKind.March => null,
    };

    /// The wait, where nothing else is done: asleep out of its hours, as the cold allows; a body that cannot move lies still.
    Next Waiting() => !CanMove ? RestHere() : Fauna.ActiveNow(world, Kind) ? new(WaitHere, StintMinutes, StintMinutes) : Slept(SleepHere()) ?? RestHere();

    Next? Asleep() => ForRest(Priority.None).Step is { } sleep ? Slept(sleep) : null;

    Next? Nap()
    {
        double debt = Body.SleepDebtMinutes;
        if (debt / SleepDebt.FullMinutes(Stats) <= IdleLinePct || Slept(SleepHere()) is not { } sleep) return null;
        int minutes = Math.Clamp((int)Math.Ceiling(debt / SleepDebt.RepayPerMinute(Stats, debt)), MinSleepMinutes, Math.Max(MinSleepMinutes, sleep.Minutes));
        return sleep with { Minutes = minutes, ForecastMinutes = minutes };
    }

    /// A sleep where it lies is one sleep: the idle pick's Work step, not a Rest step that sleeps on.
    static Next? Slept(Next? sleep) => sleep is { Steps: [{ Verb: StepVerb.Rest }] } s ? s with { Steps = null, At = null } : sleep;

    /// A melt is finished once water is wanted no longer, as drink or as the camp's store.
    Next? TakeOff()
    {
        if (!Hands) return null;
        if (StationHere is { } st)
        {
            if (TakeWater(st) is { } water) return water;
            if (Items.KgByResource(st.Ready).Any(x => x.Key != Resource.Water && x.Value > DustKg) && TakeFinished() is { } done) return done;
            if (MeltSet(st) && PrioritiesNow[Goal.Water] == Priority.None && PrioritiesNow[Goal.WaterStore] == Priority.None
                && StopWork(MeltRecipe) is { } stop) return stop;
        }
        return Allowed<TakeFinished>(t => t.Rack != null) is { } racked ? AtTheFire(racked) : null;
    }

    Next? ExploreALeg()
    {
        if (!CanMove || memory.KnowsAllGround || Weather.IsDarkOut(world, world.Minute)) return null;
        double minutesLeft = Weather.MinutesUntilDark(world, world.Minute) - DuskSlackMinutes;
        return Frontier.Next(world, memory, Here, FromHere(), ToSite(Camp), minutesLeft) is TileId leg ? GoFor(leg, "no way there").Step : null;
    }

    /// A person's Verbs.MealKcal, scaled by its weight. Hands eat what is ready in the pack, or take it up off the pile first.
    Next? Snack()
    {
        double kcal = Verbs.MealKcal * Body.WeightKg / Survival.Body.BaselineWeightKg;
        if (WhereItLies) return SnackWhereItLies(kcal);
        if (!Hands || Nausea.TooSickToEat(Body)) return null;
        if (ReadyFood(pack, raw: _ => false) is Resource food && Eat(food) is { Activity: Eat eat })
        {
            var snack = eat with { Kg = Math.Min(eat.Kg, kcal / Items.Resources[food].KcalPerKg) };
            int minutes = Work.EatMinutesFor(pack, snack);
            return new(snack, minutes, minutes);
        }
        return PileHere is { } pile && ReadyFood(pile, raw: _ => false) is Resource piled
            ? Take(piled, Math.Min(Items.Have(pile, piled), kcal / Items.Resources[piled].KcalPerKg), []) : null;
    }

    Next? SnackWhereItLies(double kcal)
    {
        if (Fauna.FoodAt(world, agent, mind, Here, smallGame: false) is not { PerMinute: > 0 } food
            || (FeedHere() ?? EatAt(LocationFeatureKind.Pool, _ => true)) is not { } meal) return null;
        int minutes = Math.Clamp((int)Math.Ceiling(kcal / food.PerMinute), NibbleMinutes, StintMinutes);
        return meal with { Minutes = minutes, ForecastMinutes = minutes };
    }
}
