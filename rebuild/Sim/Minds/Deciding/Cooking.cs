using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    FireId? FireIdHere => Fire.PitAt(world, Here);
    StationState? StationHere => FireIdHere is FireId id ? Stations.At(world, id) : null;
    static bool MeltSet(StationState st) => st.Ongoing.Any(o => o.Recipe == MeltRecipe.Id);
    static bool IsFull(Refusal refused) => refused.Missing is MissingState { Lack: Lack.StationRoom };
    long? EarliestFinish(FireId id, IEnumerable<Transformation> pieces) => pieces.Select(t => Stations.Forecast(world, id, t)).Min();

    Next AtTheFire(Activity act) => new(act, Stations.HandlingMinutes, Stations.HandlingMinutes);
    Next? TakeFinished() => Allowed<TakeFinished>(t => t.Rack == null) is { } take ? AtTheFire(take) : null;
    Next? StopWork(Recipe r) => Allowed<StopWork>(s => s.Recipe == r.Id) is { } stop ? AtTheFire(stop) : null;
    (PutOn Act, Refusal? Refused)? PutOnFire(Recipe r) => Pick<PutOn>(p => p.Recipe == r.Id && p.Rack == null);
    Next? TakeWater(StationState st) => Items.Have(st.Ready, Resource.Water) > DustKg ? TakeFinished() : null;

    Next? WaitFor(long? finish)
    {
        if (finish is not long f) return null;
        int minutes = (int)Math.Clamp(f - world.Minute, 1, StintMinutes);
        return new(WaitHere, minutes, minutes);
    }

    /// Water waiting is taken, a melt under way waited for (or its fire fed), a fire with room set melting, a full one emptied or waited on.
    Next? MeltHere()
    {
        if (FireIdHere is not FireId id || StationHere is not { } st) return null;
        if (TakeWater(st) is { } take) return take;
        var melt = MeltRecipe;
        if (st.Ongoing.FirstOrDefault(o => o.Recipe == melt.Id) is { } under)
            return !SnowAt(Here) ? StopWork(melt) : WaitFor(Stations.Forecast(world, id, under)) ?? Tend(MeltFireHours);
        if (!SnowAt(Here)) return null;
        if (!BurningHere) return Tend(MeltFireHours);
        if (Stations.FinishMinute(world, id, melt, 0) == null) return Tend(double.PositiveInfinity);
        if (PutOnFire(melt) is not var (put, refused)) return null;
        if (refused == null) return AtTheFire(put);
        return IsFull(refused) ? TakeFinished() ?? WaitFor(EarliestFinish(id, st.Working)) : null;
    }

    /// The fire here finishes the piece this recipe would take from the inventory, as it would be put on: burning, and by
    /// its forecast before it goes cold. A frozen piece cooks slower, so a fire that would finish a thawed one may not.
    bool CooksHere(Inventory from, Recipe r) =>
        BurningHere && FireIdHere is FireId id && Stations.FinishMinute(world, id, r, 0, Stations.WorkFactorIfPut(from, r)) != null;

    /// The fire here fed for a piece it would not finish as it stands, as a melt's is: null with the fire cold or nothing to feed it.
    Next? FeedToCook() => Tend(double.PositiveInfinity);

    /// Raw food carried goes on the fire here when it would finish there, else the fire is fed until it would; a cold pit
    /// here is struck for it.
    Next? CookHere()
    {
        if (StationHere is not { } st) return null;
        var carried = CookRecipes.Where(r => Items.Count(pack, Stations.InputOf(r)) > 0).ToList();
        if (!LitHere) return carried.Count > 0 ? Strike(carried.Max(r => r.Minutes) / 60.0) : null;
        foreach (var r in carried)
        {
            if (!CooksHere(pack, r))
            {
                if (FeedToCook() is { } feed) return feed;
                continue;
            }
            if (PutOnFire(r) is not var (put, refused)) continue;
            if (refused == null) return AtTheFire(put);
            if (IsFull(refused) && PrioritiesNow[Goal.Water] < Priority.Need && MeltSet(st) && StopWork(MeltRecipe) is { } stop) return stop;
        }
        return null;
    }

    bool SnowAt(TileId t) => t == Here ? Stations.SnowToMelt(world, t) : View.Ground(t).SnowDepthM >= Work.MinSnowM;

    /// Minutes to the next litre: what waits or is under way at the fire here, else as a fresh melt would (StationMinutes).
    double MeltMinutes()
    {
        if (AtCamp && FireIdHere is FireId id && StationHere is { } st)
        {
            if (Items.Have(st.Ready, Resource.Water) > DustKg) return 0;
            if (st.Ongoing.FirstOrDefault(o => o.Recipe == MeltRecipe.Id) is { } under && (BurningHere || PitHere!.HasEmbers) && Stations.Forecast(world, id, under) is long f)
                return f - world.Minute;
        }
        return StationMinutes(MeltRecipe);
    }

    /// The station's forecast at the camp fire here; elsewhere, or a fire that dies first, the recipe's time at full rate.
    double StationMinutes(Recipe r) =>
        AtCamp && FireIdHere is FireId id && (BurningHere || PitHere!.HasEmbers) && Stations.FinishMinute(world, id, r, 0) is long f ? f - world.Minute : r.Minutes;

    double CookMinutes(Leaf leaf) => RawOf(leaf) is Resource r && CookFor(r) is { } cook ? StationMinutes(cook) : 0;

    static Resource? RawOf(Leaf leaf) => leaf.Via switch { Via.PickUp => (Resource)leaf.Index, Via.Butcher or Via.Hunt => Resource.RawMeat, Via.Gather => null };

    /// Water no longer wanted: what the melt made is taken, then it is stopped, so it holds no place on the fire.
    Next? StopMelting()
    {
        if (PrioritiesNow[Goal.Water] > Priority.None || StationHere is not { } st || !MeltSet(st)) return null;
        return TakeWater(st) ?? StopWork(MeltRecipe);
    }
}
