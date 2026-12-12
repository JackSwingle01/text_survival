using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    /// Less room than this in the pack, and a duty that fills it goes back to camp to put its takings down.
    const double PackFullRoomKg = 1;
    /// Back at camp this long before dark.
    const int DuskSlackMinutes = 30;
    static readonly Interruption OnDuty = new("on its duty");

    /// The day's duty, while nothing of its own is at Need: walked to and worked at by the verbs offered there, its takings
    /// put on the camp pile, and back at camp before dark. A refusal it can wait out leaves it to the rest of the mind; any
    /// other closes the duty with the refusal's reason.
    Next? Serve()
    {
        var work = Serving();
        mind.Serving = work != null;
        return work;
    }

    Next? Serving()
    {
        if (mind.Duty is not { Closed: null } duty || !Hands) return null;
        bool dusk = Weather.IsDarkOut(world, world.Minute)
            || Weather.MinutesUntilDark(world, world.Minute) <= ToSite(Camp).MinutesTo(Here, double.PositiveInfinity) + DuskSlackMinutes;
        // Back at camp at dusk the day's takings go down and the duty closes, whatever else it sees to: a minute's work.
        if (dusk && AtCamp) return PutDownSpare(new HashSet<Resource>()) ?? Close(duty, "back at camp at dusk");
        if (ranked is [var (stat, priority), ..] && priority >= Priority.Need)
        {
            if (mind.Serving) events.Add(new DutyHeld(world.Minute, Id, Here, duty.Kind, stat, priority));
            return null;
        }
        if (dusk) return WalkTo(Camp) ?? Close(duty, "no way back to camp");
        if (RoomKg < PackFullRoomKg) return AtCamp ? PutDownSpare(new HashSet<Resource>()) : WalkTo(Camp) ?? Close(duty, "no way back to camp");
        if (duty.Kind == DutyKind.Trap && AtCamp && !pack.Gear.Any(IsSnare) && SnareToTake() is { } snare) return snare;
        if (Here != duty.At) return WalkTo(duty.At) ?? Close(duty, "no way there");
        return duty.Kind switch
        {
            DutyKind.Forage => Do<Gather>(duty, g => g.Focus == duty.Focus, Verbs.ForageMinutes),
            DutyKind.Trap => Trap(duty),
            DutyKind.Hunt => Do<HuntSmallGame>(duty, _ => true, HuntStintMinutes),
            DutyKind.Build => Build(duty),
            DutyKind.Process => Process(duty),
            DutyKind.Research => Technologies.Knows(mind, duty.Technology!)
                ? Close(duty, $"learned {Technologies.Get(duty.Technology!).Name.ToLowerInvariant()}")
                : Do<Study>(duty, st => st.Technology == duty.Technology, Technologies.Get(duty.Technology!).StudyMinutes, Technologies.NoRack),
            _ => throw new InvalidOperationException($"{Id} has a {duty.Kind} duty, which no mind works"),
        };
    }

    const int HuntStintMinutes = 30;

    static bool IsSnare(Gear g) => Items.Def(g).Tool == ToolType.Snare;

    /// One off the camp pile, else one made: what it sets is what it carries out.
    Next? SnareToTake() =>
        Allowed<PickUpGear>(p => Items.GearKinds[p.Gear].Tool == ToolType.Snare) is { } take ? new(take, 1, 1)
        : Allowed<Make>(m => m.Target == null && m.Prefer == null && Recipes.Get(m.Recipe).Result.Gear is string kind && Items.GearKinds[kind].Tool == ToolType.Snare) is { } make
            ? new(make, Verbs.UntilDoneMinutes, Recipes.Get(make.Recipe).Minutes) : null;

    /// Each snare here checked once a day and each one carried set; then the snares are seen to.
    Next? Trap(Duty duty)
    {
        bool checkedToday = memory.Place(world, Here)?.Snare is { } seen && seen.Minute >= world.Minute - Weather.MinuteOfDay(world.Minute);
        if (!checkedToday && Allowed<CheckSnare>() is { } check) return new(check, Snares.CheckMinutes, Snares.CheckMinutes);
        if (pack.Gear.Any(IsSnare)) return Do<SetSnare>(duty, _ => true, Snares.SetMinutes);
        return Close(duty, "snares seen to");
    }

    /// The recipe worked until it stands; refused after working at it, it is done.
    Next? Build(Duty duty)
    {
        bool worked = mind.Choice is Make { } was && was.Recipe == duty.Recipe;
        if (Pick<Make>(m => m.Recipe == duty.Recipe && m.Target == null && m.Prefer == null) is not { } offered) return Close(duty, "nothing to build there");
        if (offered.Refused is not { } refused) return new(offered.Act, Verbs.UntilDoneMinutes, Recipes.Get(duty.Recipe!).Minutes);
        if (WaitsOut(refused)) return null;
        return Close(duty, worked ? $"built the {Names.Lower(Recipes.Get(duty.Recipe!).Name)}" : refused.Reason);
    }

    /// At the fire and racks here: what is finished taken off, then raw goods off the pile put on, each the way its result keeps
    /// longest and, of those, the quickest; a way refused, unknown or full, is passed over for the next.
    Next? Process(Duty duty)
    {
        if (Allowed<TakeFinished>() is { } take) return new(take, Stations.HandlingMinutes, Stations.HandlingMinutes);
        var ways = Recipes.All.Where(r => r.Station != null && !Stations.FromSnow(r) && r.Result.Resource != null)
            .OrderBy(r => Items.Resources[r.Result.Resource!.Value].SpoilingRateFactor).ThenBy(r => r.Minutes).ThenBy(r => r.Id).ToList();
        bool full = false;
        foreach (var input in ways.Select(Stations.InputOf).Distinct().Where(i => Items.Have(pack, i) > Items.SliverKg))
            foreach (var r in ways.Where(r => Stations.InputOf(r) == input))
                if (Pick<PutOn>(p => p.Recipe == r.Id) is { } put)
                {
                    if (put.Refused == null) return new(put.Act, Stations.HandlingMinutes, Stations.HandlingMinutes);
                    if (put.Refused.Missing is MissingState { Lack: Lack.StationRoom }) full = true;
                }
        if (full) return Close(duty, "the racks and fire are full");
        foreach (var input in ways.Select(Stations.InputOf).Distinct())
            if (Items.Have(pack, input) <= Items.SliverKg && PileHere is { } pile && Items.Have(pile, input) is var kg and > Items.SliverKg
                && Allowed<PickUp>(p => p.Resource == input && p.From == null, p => p with { Kg = Math.Min(kg, RoomKg) }) is { } pick)
                return new(pick, 1, 1);
        return Close(duty, "nothing left to process");
    }

    /// The offered act matching, done for minutes; refused, waited out or the duty closed.
    Next? Do<T>(Duty duty, Func<T, bool> match, int minutes, string unoffered = "nothing to do there") where T : Activity
    {
        if (Pick(match) is not { } offered) return Close(duty, unoffered);
        if (offered.Refused is not { } refused) return new(offered.Act, minutes, minutes);
        return WaitsOut(refused) ? null : Close(duty, refused.Reason);
    }

    /// Dark, a fire out or cold: the day may bring them round, and the rest of the mind may see to them.
    static bool WaitsOut(Refusal refused) => refused.Missing is MissingState { Lack: Lack.Light or Lack.BurningFire or Lack.FireHeatF };

    Next? Close(Duty duty, string reason)
    {
        mind.Duty = duty with { Closed = reason };
        events.Add(new DutyClosed(world.Minute, Id, Here, duty.Kind, reason));
        return null;
    }
}
