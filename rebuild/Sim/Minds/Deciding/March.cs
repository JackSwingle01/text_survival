using static Survival.Priorities;

namespace Survival;

/// The march is a marcher's job (GLOSSARY, "Settling pass"): its priority is the march's own, and its steps are legs of the way out.
internal sealed partial class Deciding
{
    readonly SettlingPass? march = SettlingPass.MarchOf(world, agent.Id);
    const double MarchCampHours = 3, PassWaterSlackPct = 0.2;
    const int CompanySenseTiles = 16;

    bool OnTheMarch => march != null && Weather.MinutesUntilDark(world, world.Minute) > MarchCampHours * 60 && !Weather.IsDarkOut(world, world.Minute);

    /// Need by day; Critical with kin ahead on the way, which pull it on past the dusk halt, and once on the pass, where nothing
    /// but a Critical of its own stops it; at night, off the pass, none.
    Priority MarchPriority()
    {
        if (map.OnPass(Here)) return Priority.Critical;
        if (Weather.IsDarkOut(world, world.Minute)) return Priority.None;
        var routes = march!.ToExit(Id);
        if (CompanyNear().Exists(k => routes.MinutesTo(k.Tile) < routes.MinutesTo(Here))) return Priority.Critical;
        return OnTheMarch ? Priority.Need : Priority.None;
    }

    /// A Go step along the way out: to the pass's edge, where whether it is fit to start into the pass is weighed, then on through.
    Pursuit ForMarch()
    {
        var routes = march!.ToExit(Id);
        IReadOnlyList<TileId> way = routes.Reaches(Here) ? routes.RouteBack(Here) : [];
        if (way.Count == 0) return Pursuit.Cannot("no way to the pass");
        int enters = map.OnPass(Here) ? -1 : IndexOnPass(way);
        if (enters == 0 && (!march.MayEnterThePass || Body.CoreTempF < WarmAgainCoreF || Body.HydrationPct < WaterAgainPct - PassWaterSlackPct))
            return Pursuit.Cannot("not fit to start into the pass");
        var leg = enters > 0 ? way.Take(enters).ToList() : [.. way];
        double minutes = routes.MinutesTo(Here) - routes.MinutesTo(leg[^1]);
        return new Next(WaitHere, 1, minutes, leg[^1], Steps: [new PlanStep(StepVerb.Go, leg[^1])], Route: leg, RouteMinutes: minutes);
    }

    int IndexOnPass(IReadOnlyList<TileId> way)
    {
        for (int i = 0; i < way.Count; i++)
            if (map.OnPass(way[i])) return i;
        return -1;
    }

    List<Agent>? companyNear;

    List<Agent> CompanyNear() => companyNear ??= march == null ? []
        : [.. Nearby.People(world).Where(k => MapGen.Manhattan(k.Tile, Here) <= CompanySenseTiles && Company.IsCompany(agent, k))];
}
