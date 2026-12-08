using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    // ---- dirty: wash here, or where the view says there is water or snow to wash in ----

    Next? WashHere() => Allowed<Wash>() is { } wash ? new(wash, Work.WashMinutes, Work.WashMinutes) : null;

    /// Refused for want of water only, a trip to where it forecasts washing water (Work.WashingWaterAt).
    Next? ForWash(Priority priority)
    {
        if (Pick<Wash>() is not var (wash, refused)) return null;
        if (refused == null) return new(wash, Work.WashMinutes, Work.WashMinutes);
        if (refused.Missing is not MissingResource) return null;
        var here = FromHere();
        ToSite(Camp);
        Source? At(TileId t) => t != Here && here.Reaches(t) && Work.WashingWaterAt(View, t) ? new Source(1) : null;
        bool Passes(TileId t) => Survives(t, Work.WashMinutes, Activities.HoldOf<Wash>(), Camp);
        TileId? to = Planner.Choose(world, Id, View, Ask(Stat.Dirty, priority, Work.WashMinutes), At, accept: Passes).At;
        if (to is not TileId t || t == Here) return null;
        double trip = here.Minutes[t] + ToSite(Camp).MinutesTo(t, here.Minutes[t]) + Work.WashMinutes;
        return WalkTo(t) is { } go ? go with { ForecastMinutes = trip, At = t } : null;
    }

    Next? WashBeforeIdling() => Effects.Severity(Body, EffectKind.Dirty) > 0 ? WashHere() : null;
}
