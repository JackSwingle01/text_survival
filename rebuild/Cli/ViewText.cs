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
        foreach (var x in v.Vitals) yield return string.Join(", ", [$"{x.Stat}: {Pct(x.Pct)}", .. x.Details]);
        var p = v.Place;
        yield return $"place: {p.Name} ({p.Terrain}) at {p.X},{p.Y}{(p.Camp ? ", camp" : "")}{(p.Dark ? ", dark" : "")}";
        if (p.Story != null) yield return $"story: {p.Story}";
        if (v.Fire is { } f)
        {
            yield return $"fire: {f.Phase}, {f.TemperatureF:0}°F, {f.FuelHours:0.0} h of fuel, embers {f.EmberHours:0.0} h{(f.CharcoalKg > 0 ? $", {f.CharcoalKg:0.00} kg charcoal" : "")}";
            if (f.Fuel.Count > 0) yield return $"fire fuel: {string.Join(", ", f.Fuel.Select(x => $"{x.Name} {x.Kg:0.00} kg {(x.Burning ? "burning" : "waiting")} ({x.Hours:0.0} h)"))}";
        }
        foreach (var a in v.Alerts) yield return $"alert: {Alert(a)}";
        if (v.Body.Effects.Count > 0) yield return $"effects: {string.Join(", ", v.Body.Effects.Select(e => $"{e.Name} {Pct(e.Severity)}"))}";
        if (v.Body.Injuries.Count > 0) yield return $"injuries: {string.Join(", ", v.Body.Injuries.Select(i => i.Text))}";
        yield return $"pack: {v.Pack.PackKg:0.0}/{v.Pack.CapacityKg:0} kg";
        foreach (var w in v.Walk) yield return $"{w.Label.ToLowerInvariant()}: {Walk(w)}";
    }

    /// A walk as the page's walk button shows it, read from this view: never stale after a step.
    static string Walk(VerbDto w)
    {
        if (w.Refused != null) return $"refused: {w.Refused}";
        return w.Trip is { } trip ? Trip(trip) : w.Minutes is int m ? $"{m} min" : "until done";
    }

    static string Trip(TripDto trip) => $"{trip.TotalMinutes} min to {trip.To}{(trip.Risk is { } r ? $", {r.TotalPct * 100:0.#}% injury risk" : "")}";

    public static string Alert(AlertDto a) => $"{a.Text}{(a.Lines.Count > 0 ? $" ({string.Join("; ", a.Lines)})" : "")}";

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

    /// What `verbs` prints: every verb numbered, under its heading, then unfinished work on a pile and the forage ground.
    /// group: one heading's verbs alone. Without it, a refused recipe is left out, and counted: there are dozens.
    public static IEnumerable<string> Verbs(ViewDto v, IReadOnlyList<NumberedVerb> numbered, string? group = null)
    {
        string? heading = null;
        int refusedMakes = 0;
        foreach (var ((g, verb, feature), n) in numbered.Select((x, i) => (x, i + 1)))
        {
            if (group != null && !g.StartsWith(group, StringComparison.OrdinalIgnoreCase)) continue;
            if (group == null && g == VerbChoice.MakeGroup && verb.Refused != null)
            {
                refusedMakes++;
                continue;
            }
            if (g != heading)
            {
                heading = g;
                yield return $"  [{g}]{(feature != null ? Shown(feature) : "")}";
            }
            yield return $"  {n,3}. {Line(v, verb)}";
            foreach (var extra in Details(v.Body.CoreTempF, verb)) yield return $"         {extra}";
        }
        // No verb names it, so a pile of nothing else has no heading above.
        var unfinished = v.LocationFeatures.Where(t => group == null || t.Name.StartsWith(group, StringComparison.OrdinalIgnoreCase))
            .SelectMany(t => (t.Unfinished ?? []).Select(work => $"  [{t.Name}] {work}")).ToList();
        foreach (var line in unfinished) yield return line;
        if (refusedMakes > 0) yield return $"  ({refusedMakes} more recipes, refused for now: `verbs make` lists them)";
        if (heading == null && unfinished.Count == 0 && group != null) yield return $"  (no heading '{group}': {string.Join(", ", numbered.Select(x => x.Group).Distinct())})";
        if (group == null && v.Forage is { } f)
        {
            yield return $"  [forage ground] {(f.Quality is { } q ? $"{q}, " : "")}searched: {f.Effort}, yield {Pct(f.Yield.TotalPct)}";
            foreach (var x in f.Foci) yield return $"     focus {x.Focus}: {x.Hint}";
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
        if (v.Trip is { } trip) parts.Add($"[{Trip(trip)}]");
        else if (v.Kind == "fight-move") parts.Add("[do Move X Y]");
        else parts.Add(v.Minutes is int m ? $"[{m} min]" : "[until done]");
        if (v.Durations is { } d) parts.Add($"[runs {string.Join("/", d)} min]");
        if (v.Uses is { } uses) parts.Add($"[uses {string.Join(", ", uses)}]");
        if (v.Does != null) parts.Add($"[{string.Join(", ", v.Does)}]");
        if (v.Make is { } mk && v.Refused == null) parts.Add($"[{Pct(mk.PlainPct)} as planned]");
        if (v.Progress is { } p) parts.Add($"[{(p.FinishMinute is long at ? $"ready {Clock(view, at)}" : "not getting on")}{(p.Why is { } why ? $", {why}" : "")}]");
        return string.Join(" ", parts);
    }

    static IEnumerable<string> Details(double coreF, VerbDto v)
    {
        int k = 0;
        if (v.CoreAfterDurationsF is { } cores)
            foreach (var (minutes, core) in v.Durations!.Zip(cores)) yield return $"{minutes} min: core {coreF:0.0} → {core:0.0}°F (est.)";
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
        var terms = o.Terms.Where(t => Math.Round(t.DeltaPct * 100) != 0).Select(t => $" {(t.DeltaPct >= 0 ? "+" : "")}{Pct(t.DeltaPct)} {t.Factor}");
        return $"  {what}: {o.Base} {Pct(o.BasePct)}{string.Concat(terms)} = {Pct(o.TotalPct)}{(o.Capped ? " (capped)" : "")}";
    }

    /// How what was under way ended, and a forage's haul.
    public static IEnumerable<string> Ended(UnderwayDto j)
    {
        yield return j.Outcome == "refused" ? $"  {j.Label}: refused: {j.Reason}"
            : $"  {j.Label}: {j.Outcome} after {j.DoneMinutes} min{(j.Reason != null ? $": {j.Reason}" : "")}";
        if (j.Finds is { Count: > 0 } finds) yield return $"  found: {string.Join(", ", finds.Select(f => $"{f.Name} {f.Quantity}"))}";
    }

    public static IEnumerable<string> Pack(PackDto p)
    {
        yield return $"pack: {p.PackKg:0.0}/{p.CapacityKg:0} kg";
        foreach (var s in p.Stacks) yield return $"  {s.Name}: {s.Amount} ({s.Kg:0.00} kg, {s.Kind}){Facts(s.Facts)}";
        foreach (var g in p.Gear) yield return $"  gear: {Gear(g)}";
        foreach (var g in p.Worn) yield return $"  worn: {Gear(g)}";
        foreach (var x in p.Projects) yield return $"  unfinished: {x.Name}, {Pct(x.ProgressPct)}";
    }

    static string Gear(GearDto g) =>
        $"{g.Name}{(g.Slot is { } slot ? $" ({slot})" : "")}{(g.Holds is { } holds ? $", {holds}" : "")}, {Pct(g.ConditionPct)}, {g.Kg:0.00} kg{Facts(g.Facts)}";

    static string Facts(IReadOnlyList<FactDto> facts) => facts.Count == 0 ? "" : $" [{string.Join(", ", facts.Select(f => $"{f.Label} {f.Value}"))}]";

    public static IEnumerable<string> Body(ViewDto v)
    {
        var b = v.Body;
        yield return $"core: {b.CoreTempF:0.0}°F";
        yield return $"blood: {Pct(b.BloodPct)}";
        yield return $"stomach: {b.CaloriesKcal:0} kcal";
        yield return $"water: {b.HydrationMl:0} ml";
        yield return $"rested: {Pct(b.RestedPct)}";
        yield return $"clothing: {b.Clothing.Clo:0.00} clo";
        yield return $"feels: {v.Feels.TotalF:0}°F{string.Concat(v.Feels.Terms.Select(t => $", {t.Name} {t.DeltaF:+0;-0}°F"))}";
        foreach (var x in b.Impaired) yield return $"impaired: {x.Name} {Pct(x.Pct)}";
        foreach (var e in b.Effects) yield return $"effect: {e.Name} {Pct(e.Severity)}";
        foreach (var i in b.Injuries) yield return $"injury: {i.Text}{(i.Cause is { } c ? $", from {c}" : "")}";
        foreach (var s in b.Skills) yield return $"skill: {s.Name} {s.Level}";
    }

    /// The map's codes, with the names the page's hover gives them; a frozen lake in lower case, as the page draws ice.
    static readonly (char Code, string Name)[] Legend = [('@', "you"), ('.', "never seen"), ('F', "forest"), ('C', "clearing"), ('P', "plain"),
        ('H', "hills"), ('W', "lake"), ('w', "frozen lake"), ('M', "marsh"), ('R', "rock"), ('X', "mountain"), ('D', "deep water"),
        ('d', "frozen deep water"), ('c', "cave"), ('e', "cave mouth")];

    /// The map as the player knows it: one character per tile, the legend of the codes on it, then what is remembered on
    /// it, ravines and cliffs (edges between tiles, which the page draws) among them. radius: only the tiles that near
    /// the player, with their coordinates.
    public static IEnumerable<string> Map(ViewDto v, int? radius = null)
    {
        var m = v.Map;
        var codes = m.Known.ToCharArray();
        foreach (int i in m.FrozenWater) codes[i] = char.ToLowerInvariant(codes[i]);
        codes[v.Place.Y * m.Width + v.Place.X] = '@';
        int r = radius ?? Math.Max(m.Width, m.Height);
        int x0 = Math.Max(0, v.Place.X - r), x1 = Math.Min(m.Width - 1, v.Place.X + r);
        int y0 = Math.Max(0, v.Place.Y - r), y1 = Math.Min(m.Height - 1, v.Place.Y + r);
        bool inside(int x, int y) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

        if (radius != null) yield return $"  x {x0} to {x1}, y {y0} to {y1}; north is up";
        if (radius != null) yield return $"      {Ruler(x0, x1)}";
        var shown = new HashSet<char>();
        for (int y = y0; y <= y1; y++)
        {
            var row = new string(codes, y * m.Width + x0, x1 - x0 + 1);
            shown.UnionWith(row);
            yield return radius != null ? $"  {y,3} {row}" : $"  {row}";
        }
        yield return $"legend: {string.Join(", ", Legend.Where(l => shown.Contains(l.Code)).Select(l => $"{l.Code} {l.Name}"))}";
        if (m.CampX is int cx && m.CampY is int cy && inside(cx, cy)) yield return $"camp: {cx},{cy}";
        foreach (var n in m.Named.Where(n => inside(n.X, n.Y))) yield return $"named: {n.Name} at {n.X},{n.Y}";
        foreach (var e in m.Edges.Where(e => inside(e.Ax, e.Ay) || inside(e.Bx, e.By))) yield return $"{e.Kind}: between {e.Ax},{e.Ay} and {e.Bx},{e.By}";
        foreach (var p in m.Places.Where(p => inside(p.X, p.Y)))
        {
            var things = new[] { p.Fire is { } f ? $"fire {f}{(p.FireHoursLeft is double h ? $" ({h:0.0} h)" : "")}" : null, p.Shelter, p.Bedding, p.Carcass ? "carcass" : null,
                p.Bones ? "bones" : null, p.Body ? "a body" : null, p.Pile ? "pile" : null, p.Cache ? "cache" : null, p.Rack ? "rack" : null, p.Den ? "den" : null,
                p.Hurt ? "hurt here" : null, p.Station is { } s ? $"station {s} {p.StationWhat?.ToLowerInvariant()}" : null, p.Discovery ? "a find" : null, p.Forage is { } fo ? $"forage {fo}" : null,
                p.SmallGame is { } sg ? $"small game {sg} ({Clock(v, p.SmallGameMinute!.Value)})" : null };
            yield return $"place {p.X},{p.Y}: {string.Join(", ", things.Where(t => t != null))} (seen {Clock(v, p.SeenMinute)})";
        }
        foreach (var s in m.Sightings.Where(s => inside(s.X, s.Y))) yield return $"sighting {s.X},{s.Y}: {s.Count} {s.Name ?? s.Species}{(s.Activity is { } a ? $", {a.ToLowerInvariant()}" : "")} ({Clock(v, s.Minute)})";
        foreach (var t in m.Tracks.Where(t => inside(t.X, t.Y))) yield return $"tracks {t.X},{t.Y}: {t.Maker}, {t.Reading}, heading {t.Heading} ({t.Pattern}), {t.AgeMinutes / 60} h old";
    }

    /// Column numbers over a stretch of map: each multiple of 10 written from its own column.
    static string Ruler(int x0, int x1)
    {
        var ruler = new string(' ', x1 - x0 + 4).ToCharArray();
        for (int x = x0; x <= x1; x++)
            if (x % 10 == 0) x.ToString().CopyTo(ruler.AsSpan(x - x0));
        return new string(ruler).TrimEnd();
    }

    /// A known tile's menu (ViewDto.Look): its sheet, then who is there, each with what they are doing and what is on their mind.
    public static IEnumerable<string> Menu(ViewDto v, TileMenuDto menu)
    {
        foreach (var line in Sheet(v, menu.Sheet ?? throw new ArgumentException("A tile never seen has no sheet", nameof(menu)))) yield return line;
        if (menu.Actors.Count == 0) yield break;
        yield return "  [Who is here]";
        foreach (var a in menu.Actors)
        {
            yield return $"    {a.Name}: {a.Doing}{(a.Group is { } group ? $" ({group})" : "")}";
            if (a.Opinion is { } o) foreach (var line in Opinion(v, o)) yield return line;
            foreach (var line in a.Panel.Mind) yield return $"      {line}";
        }
    }

    /// The sheet of a looked-at tile: its groups, each fact on its line, the facts beneath it indented.
    static IEnumerable<string> Sheet(ViewDto v, TileSheetDto s)
    {
        yield return $"{s.Title} at {s.X},{s.Y}{(s.SeenMinute is long seen ? $", as you last saw it ({Clock(v, seen)})" : ", in sight")}";
        foreach (var g in s.Groups.Where(g => g.Entries.Count > 0))
        {
            yield return $"  [{g.Title}]";
            foreach (var e in g.Entries)
            {
                yield return $"    {Fact(v, e.Fact)}";
                foreach (var line in e.Lines) yield return $"      {Fact(v, line)}";
                if (e.Opinion is { } o) foreach (var line in Opinion(v, o)) yield return line;
            }
        }
    }

    static IEnumerable<string> Opinion(ViewDto v, OpinionDto o)
    {
        yield return $"      Opinion of you: {(o.Value > 0 ? "+" : "")}{o.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
        foreach (var cause in o.Causes) yield return $"      {Fact(v, cause)}";
    }

    static string Fact(ViewDto v, SheetFactDto f) => $"{f.Label}{(f.Value is { } value ? $": {value}" : "")}{(f.Minute is long at ? $" ({Clock(v, at)})" : "")}";
}
