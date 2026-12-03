using Survival.Web;

namespace Survival.Cli;

/// A view as plain text, one fact per line, no colour: what the page draws from the same view.
static class ViewText
{
    const int MinutesPerDay = 1440;

    /// "day 2 06:30": a world minute on the view's clock.
    public static string Clock(ViewDto v, long minute)
    {
        long sinceDayStart = minute - (v.Minute - v.Clock.MinuteOfDay);
        long day = v.Clock.Day + (long)Math.Floor(sinceDayStart / (double)MinutesPerDay);
        long ofDay = ((sinceDayStart % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;
        return $"day {day} {ofDay / 60:00}:{ofDay % 60:00}";
    }

    static string OfDay(int minuteOfDay) => $"{minuteOfDay / 60:00}:{minuteOfDay % 60:00}";

    public static string Pct(double fraction) => $"{fraction * 100:0}%";

    public static string Log(ViewDto v, LogDto line) => $"  [{Clock(v, line.Minute)}] {line.Text}";

    public static IEnumerable<string> Status(ViewDto v)
    {
        var c = v.Clock;
        string light = c.DaylightLeftMinutes > 0 ? $"dark at {OfDay(c.DarkAtMinute)}" : $"light at {OfDay(c.LightAtMinute)}";
        yield return $"time: {Clock(v, v.Minute)}, {c.Season}, {c.Light}, {light}";
        yield return $"weather: {c.Sky}, {c.AirF:0}°F, wind {c.WindMph:0} mph {c.WindDirection}, feels {v.Feels.TotalF:0}°F";
        foreach (var x in v.Vitals) yield return $"{x.Stat}: {Pct(x.Pct)}{(x.Priority == "none" ? "" : $" ({x.Priority})")}, {x.Detail}";
        var p = v.Place;
        yield return $"place: {p.Name} ({p.Terrain}) at {p.X},{p.Y}{(p.Camp ? ", camp" : "")}{(p.Dark ? ", dark" : "")}";
        if (p.Story != null) yield return $"story: {p.Story}";
        if (v.Fire is { } f)
        {
            yield return $"fire: {f.Phase}, {f.TemperatureF:0}°F, {f.FuelHours:0.0} h of fuel, embers {f.EmberHours:0.0} h{(f.CharcoalKg > 0 ? $", {f.CharcoalKg:0.00} kg charcoal" : "")}";
            if (f.Fuel.Count > 0) yield return $"fire fuel: {string.Join(", ", f.Fuel.Select(x => $"{x.Name} {x.Kg:0.00} kg {(x.Burning ? "burning" : "waiting")} ({x.Hours:0.0} h)"))}";
        }
        foreach (var a in v.Alerts) yield return $"alert: {a.Text}{(a.Lines.Count > 0 ? $" ({string.Join("; ", a.Lines)})" : "")}";
        if (v.Body.Effects.Count > 0) yield return $"effects: {string.Join(", ", v.Body.Effects.Select(e => $"{e.Name} {Pct(e.Severity)}"))}";
        if (v.Body.Injuries.Count > 0) yield return $"injuries: {string.Join(", ", v.Body.Injuries)}";
        yield return $"carrying: {v.Pack.CarriedKg:0.0}/{v.Pack.CapacityKg:0} kg";
    }

    /// The run's end, or null while it goes on.
    public static string? Ending(ViewDto v) => v.Outcome switch
    {
        "surviving" => null,
        "crossed" => $"You crossed the pass on {Clock(v, v.Minute)}. The run is won.",
        _ => $"You are dead{(v.Death is { } d ? $" ({d.Cause}{(d.By is { } by ? $", by {by}" : "")})" : "")}. The run is over.",
    };

    public static IEnumerable<string> Receipt(ViewDto v, ReceiptDto r)
    {
        yield return $"  -- {r.Title}, since {(r.SinceMinute is long s ? Clock(v, s) : "you first came")} --";
        foreach (var line in r.Lines) yield return $"   {Log(v, line)}";
    }

    public static IEnumerable<string> Fight(CombatDto c)
    {
        yield return $"fight: round {c.Round}, {c.Zone}, {c.TargetM:0.0} m to the one faced, can move {c.MoveM:0} m, grid {c.Size}x{c.Size}";
        foreach (var u in c.Units)
            yield return $"  unit {u.Index}: {u.Name} at {u.X},{u.Y}, {u.State}, {u.Condition}{(u.Weapon is { } w ? $", {w}" : "")}{(u.InField ? "" : ", out of the field")}{(c.Target == u.Index ? ", faced" : "")}";
        foreach (var t in c.Targets) yield return $"  enemy {t.Index}: {t.Name}, {t.DistanceM:0.0} m{(t.Facing ? ", faced" : "")}";
        if (c.Chase is { } ch) yield return $"  chase: {ch.Name}, {Pct(ch.Pct)} to run it down, {ch.Seconds:0} s over {ch.Metres:0} m";
    }

    /// What `verbs` prints: every verb numbered, under its heading, then the forage ground.
    public static IEnumerable<string> Verbs(ViewDto v, IReadOnlyList<NumberedVerb> numbered)
    {
        string? group = null;
        int n = 0;
        foreach (var (g, verb, feature) in numbered)
        {
            if (g != group)
            {
                group = g;
                yield return $"  [{g}]{(feature != null ? Shown(feature) : "")}";
            }
            yield return $"  {++n,3}. {Line(v, verb)}";
            foreach (var extra in Details(verb)) yield return $"         {extra}";
        }
        if (v.Forage is { } f)
        {
            yield return $"  [forage ground] {(f.Quality is { } q ? $"{q}, " : "")}searched: {f.Effort}, yield {Pct(f.Yield.TotalPct)}";
            foreach (var x in f.Foci) yield return $"     focus {x.Focus}: {x.Hint}";
            foreach (var x in f.Clues) yield return $"     clue: {x.Text}{(x.Focus is { } to ? $" (points to {to})" : "")}";
        }
    }

    /// The action a location feature shows for itself, or Interact.
    static string Shown(LocationFeatureDto f)
    {
        string? action = f.Menu.FirstOrDefault(m => m.Id == f.Action)?.Label;
        return action != null ? $" - {action}" : f.Interact ? " - Interact" : "";
    }

    static string Line(ViewDto view, VerbDto v)
    {
        var parts = new List<string> { v.Label };
        if (v.Refused != null) parts.Add($"(refused: {v.Refused})");
        if (v.Odds != null) parts.Add($"[{Pct(v.Odds.TotalPct)}]");
        if (v.Trip is { } trip) parts.Add($"[{trip.TotalMinutes} min to {trip.To}{(trip.Risk is { } r ? $", {r.TotalPct * 100:0.#}% injury risk" : "")}]");
        else if (v.Kind == "fight-move") parts.Add("[do Move X Y]");
        else parts.Add(v.Minutes is int m ? $"[{m} min]" : "[until done]");
        if (v.Durations is { } d) parts.Add($"[runs {string.Join("/", d)} min]");
        if (v.Uses is { } uses) parts.Add($"[uses {string.Join(", ", uses)}]");
        if (v.Does != null) parts.Add($"[{v.Does}]");
        if (v.Make is { } mk && v.Refused == null) parts.Add($"[{Pct(mk.PlainPct)} as planned]");
        if (v.Progress is { } p) parts.Add($"[{(p.FinishMinute is long at ? $"ready {Clock(view, at)}" : "not getting on")}{(p.Why is { } why ? $", {why}" : "")}]");
        return string.Join(" ", parts);
    }

    static IEnumerable<string> Details(VerbDto v)
    {
        int k = 0;
        foreach (var x in v.Variants ?? []) yield return $"{++k}) {x.Label}{(x.Refused != null ? $" (refused: {x.Refused})" : "")}{(x.Minutes is int m ? $" [{m} min]" : "")}";
        if (v.Make is { } mk)
        {
            yield return $"makes {mk.Result} ({mk.Category}), {mk.WorkMinutes} min of work{(mk.ProgressPct is double done && done > 0 ? $", {Pct(done)} done" : "")}";
            if (mk.Materials.Count + mk.Tools.Count + mk.Requires.Count > 0)
                yield return $"takes {string.Join(", ", mk.Materials.Concat(mk.Tools).Concat(mk.Requires))}";
            if (v.Refused == null) foreach (var o in mk.Outcomes) yield return $"{Pct(o.Odds.TotalPct)} {o.Text}";
        }
    }

    /// An odds sheet: the base, each factor's signed share, the total.
    public static string Odds(string what, OddsDto o)
    {
        var terms = string.Join(" ", o.Terms.Select(t => $"{(t.DeltaPct >= 0 ? "+" : "")}{Pct(t.DeltaPct)} {t.Factor}"));
        return $"  {what}: {o.Base} {Pct(o.BasePct)} {terms} = {Pct(o.TotalPct)}{(o.Capped ? " (capped)" : "")}";
    }

    /// How a job ended, and a forage's haul.
    public static IEnumerable<string> JobEnd(JobDto j)
    {
        yield return j.Outcome == "refused" ? $"  {j.Label}: refused: {j.Reason}"
            : $"  {j.Label}: {j.Outcome} after {j.DoneMinutes} min{(j.Reason != null ? $": {j.Reason}" : "")}";
        if (j.Finds is { Count: > 0 } finds) yield return $"  found: {string.Join(", ", finds.Select(f => $"{f.Name} {f.Quantity}"))}";
        if (j.Mood != null) yield return $"  {j.Mood}{(j.Luck != null ? $" ({j.Luck} luck)" : "")}";
    }

    public static IEnumerable<string> Pack(PackDto p)
    {
        yield return $"carrying: {p.CarriedKg:0.0}/{p.CapacityKg:0} kg";
        foreach (var s in p.Stacks) yield return $"  {s.Name}: {s.Amount} ({s.Kg:0.00} kg, {s.Kind}){Facts(s.Facts)}";
        foreach (var g in p.Gear) yield return $"  gear: {Gear(g)}";
        foreach (var g in p.Worn) yield return $"  worn: {Gear(g)}";
        foreach (var x in p.Projects) yield return $"  unfinished: {x.Name}, {Pct(x.ProgressPct)}";
    }

    static string Gear(GearDto g) => $"{g.Name}{(g.Slot is { } slot ? $" ({slot})" : "")}, {Pct(g.ConditionPct)}, {g.Kg:0.00} kg{Facts(g.Facts)}";

    static string Facts(IReadOnlyList<FactDto> facts) => facts.Count == 0 ? "" : $" [{string.Join(", ", facts.Select(f => $"{f.Label} {f.Value}"))}]";

    public static IEnumerable<string> Body(ViewDto v)
    {
        var b = v.Body;
        yield return $"core: {b.CoreTempF:0.0}°F";
        yield return $"blood: {Pct(b.BloodPct)}";
        yield return $"stomach: {b.CaloriesKcal:0} kcal";
        yield return $"water: {b.HydrationMl:0} ml";
        yield return $"rested: {Pct(b.RestedPct)}";
        yield return $"clothing: {b.ClothingClo:0.00} clo";
        yield return $"feels: {v.Feels.TotalF:0}°F{string.Concat(v.Feels.Terms.Select(t => $", {t.Name} {t.DeltaF:+0;-0}°F"))}";
        foreach (var x in b.Impaired) yield return $"impaired: {x.Name} {Pct(x.Pct)}";
        foreach (var e in b.Effects) yield return $"effect: {e.Name} {Pct(e.Severity)}";
        foreach (var i in b.Injuries) yield return $"injury: {i}";
        foreach (var s in b.Skills) yield return $"skill: {s.Name} {s.Level}";
    }

    /// The map as the player knows it: one character per tile ('.' never seen, else the terrain's code), '@' for the player.
    public static IEnumerable<string> Map(ViewDto v)
    {
        var m = v.Map;
        for (int y = 0; y < m.Height; y++)
        {
            var row = m.Known.Substring(y * m.Width, m.Width).ToCharArray();
            if (y == v.Place.Y) row[v.Place.X] = '@';
            yield return $"  {new string(row)}";
        }
        yield return $"camp: {m.CampX},{m.CampY}";
        foreach (var n in m.Named) yield return $"named: {n.Name} at {n.X},{n.Y}";
        foreach (var p in m.Places)
        {
            var things = new[] { p.Fire is { } f ? $"fire {f}{(p.FireHoursLeft is double h ? $" ({h:0.0} h)" : "")}" : null, p.Shelter, p.Carcass ? "carcass" : null,
                p.Pile ? "pile" : null, p.Den ? "den" : null, p.Hurt ? "hurt here" : null, p.Station is { } s ? $"station {s}" : null, p.Forage is { } fo ? $"forage {fo}" : null };
            yield return $"place {p.X},{p.Y}: {string.Join(", ", things.Where(t => t != null))} (seen {Clock(v, p.SeenMinute)})";
        }
        foreach (var s in m.Sightings) yield return $"sighting {s.X},{s.Y}: {s.Count} {s.Name ?? s.Species}{(s.Activity is { } a ? $", {a.ToLowerInvariant()}" : "")} ({Clock(v, s.Minute)})";
        foreach (var t in m.Tracks) yield return $"tracks {t.X},{t.Y}: {t.Maker}, {t.Reading}, heading {t.Heading} ({t.Pattern}), {t.AgeMinutes / 60} h old";
    }
}
