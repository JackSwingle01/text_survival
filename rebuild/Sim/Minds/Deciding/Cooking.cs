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
    Next? TakeWater(StationState st) => Items.Have(st.Ready, Resource.Water) > DustKg
        ? MixesStagnant(st.Ready) ? PourStagnantFor(st.Ready) : TakeFinished() : null;

    /// Carried water is one amount, so fresh water taken into Stagnant water turns Stagnant.
    bool MixesStagnant(Inventory from) => Stagnant(pack) && !Stagnant(from);

    /// The Stagnant water, a Critical thirst's reserve, is poured out where as much fresh water is there to take; with less, that is left.
    Next? PourStagnantFor(Inventory from) => Items.Have(from, Resource.Water) >= Items.Have(pack, Resource.Water) - DustKg
        && Allowed<PourOut>(amount: p => p with { Liters = Items.Have(pack, Resource.Water) }) is { } pour ? new(pour, 1, 1) : null;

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

    /// The fire's forecast finishes the piece as it would be put on: a frozen one cooks slower, so one that thawed may finish where it does not.
    bool CooksHere(Inventory from, Recipe r) =>
        BurningHere && FireIdHere is FireId id && Stations.FinishMinute(world, id, r, 0, Stations.WorkFactorIfPut(from, r)) != null;

    /// Raw food carried goes on the fire here when it would finish; what it means to cook is fed for until it would, and at camp a cold pit is struck for it.
    Next? CookHere()
    {
        if (StationHere is not { } st) return null;
        var carried = CookRecipes.Where(r => Items.Count(pack, Stations.InputOf(r)) > 0).ToList();
        var forTheFire = carried.Where(r => ForTheFire().Contains(Stations.InputOf(r))).ToList();
        if (!LitHere) return AtCamp && forTheFire.Count > 0 ? Strike(forTheFire.Max(r => r.Minutes) / 60.0) : null;
        bool full = false;
        foreach (var r in carried.Where(r => CooksHere(pack, r)))
        {
            if (PutOnFire(r) is not var (put, refused)) continue;
            if (refused == null) return AtTheFire(put);
            if (IsFull(refused) && PrioritiesNow[Goal.Water] < Priority.Need && MeltSet(st) && StopWork(MeltRecipe) is { } stop) return stop;
            full |= IsFull(refused);
        }
        return !full && forTheFire.Any(r => !CooksHere(pack, r)) ? Tend(double.PositiveInfinity) : null;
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
