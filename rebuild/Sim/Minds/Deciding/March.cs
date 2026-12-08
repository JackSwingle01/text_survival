using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    // ---- the march (SettlingPass): by day toward the crossing, its camp wherever it stops ----

    readonly SettlingPass? march = SettlingPass.MarchOf(world, agent.Id);
    const double MarchCampHours = 3, PassWaterSlackPct = 0.2;
    const int KinSenseTiles = 16;

    bool OnTheMarch => march != null && Weather.MinutesUntilDark(world, world.Minute) > MarchCampHours * 60 && !Weather.IsDarkOut(world, world.Minute);

    /// Hunger is marched through; kin ahead on the way pull it on past the dusk halt and all but Critical (GLOSSARY, "Settling pass").
    Next? March()
    {
        if (march == null) return null;
        var routes = march.ToExit(Id);
        bool committed = map.OnPass(Here);
        if (!committed)
        {
            if (Weather.IsDarkOut(world, world.Minute)) return null;
            bool pulled = KinNear().Exists(k => routes.MinutesTo(k.Tile) < routes.MinutesTo(Here));
            if (!OnTheMarch && !pulled) return null;
            bool holds(Stat s) => pulled ? PrioritiesNow[s] == Priority.Critical
                : PrioritiesNow[s] >= Priority.Need && !(s == Stat.Food && PrioritiesNow[s] == Priority.Need);
            if (Ladder.Any(holds)) return null;
        }
        IReadOnlyList<TileId> way = routes.Reaches(Here) ? routes.RouteBack(Here) : [];
        if (way is not [var to, ..]) return null;
        if (!committed && map.OnPass(to) && (!march.MayEnterThePass || Body.CoreTempF < WarmAgainCoreF || Body.HydrationPct < WaterAgainPct - PassWaterSlackPct))
            return null;
        return ToNext(Runner.WalkRoute(way));
    }

    List<Agent>? kinNear;

    List<Agent> KinNear() => kinNear ??= march == null ? []
        : [.. Nearby.People(world).Where(k => MapGen.Manhattan(k.Tile, Here) <= KinSenseTiles && Company.IsCompany(agent, k))];
}
