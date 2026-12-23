using System.Globalization;
using System.Text;

namespace Survival.Web;

/// Builds one view from the player's side of the world: what Verbs.At offers, what the player
/// remembers (Memory: explored tiles, remembered places, sightings), what they can see now, their
/// body by its priorities, the sky. The map never reads the truth about a place out of sight: a fire is
/// drawn as it was last seen (clean-room decision 7).
sealed class ViewBuilder(World world, int gen, AgentId? who = null)
{
    /// Every verb this view lists, by id, for the host to start.
    public readonly List<(string Id, Verb Verb)> Verbs = [];
    /// Every fight move this view lists (Here.Fight), by id.
    public readonly List<(string Id, Verb Verb)> CombatVerbs = [];

    /// Predators seen within this many tiles in the last few hours make an alert.
    public const int NearbyTiles = 6;
    public const long NearbyMinutes = 180;

    int _n;
    /// The one whose side this is: the player, or for Panel any person.
    readonly Agent _player = world.Agent(who ?? AgentId.Player);
    GeneratedMap M => Map.Of(world);

    public ViewDto Build(GameHost.Underway? underway, ReceiptDto? receipt, IReadOnlyList<LogDto> log, IReadOnlyList<LogDto> fightLines)
    {
        var p = _player;
        var body = p.Body;
        var outcome = Map.Outcome(world);
        var here = Survival.Verbs.At(world, AgentId.Player);
        var priorities = Priorities.Of(world, AgentId.Player);
        var sky = Weather.At(world, world.Minute);
        // What the player feels doing what they are doing, sheltered as it keeps them (Sim.Feels); idle, waiting.
        var feeling = Sim.Feels(world, AgentId.Player, underway is { Finished: false } ? underway.Activity : new Wait(AgentId.Player));
        var exposure = feeling.Exposure;

        var features = here.LocationFeatures.Select(t =>
        {
            // A clearing verb leads the menu, so the action shown for it can be run; what the player's body can never do is not shown.
            List<Verb> verbs = [.. t.Verbs.Where(v => v.Refused?.Never != true)];
            var menu = verbs.Select(Dto).ToList();
            string? action = t.Action is { } a ? menu[IndexIn(verbs, a)].Id : null;
            var f = t.LocationFeature;
            string? icon = f.Kind == LocationFeatureKind.Agent ? Words.SpeciesIcon(world.Agent(new AgentId(f.Index)).Species)
                : f.Kind == LocationFeatureKind.Pool ? Words.PoolIcon(Pools.Def(world, new PoolId(f.Tile, f.Index)))
                : null;
            return new LocationFeatureDto(Words.Code(f.Kind), t.Name, [.. t.Conditions.Select(c => new ConditionDto(c.Name, c.Blocking))], action, t.Interact, menu, icon,
                f.Kind == LocationFeatureKind.Pile ? Making.UnfinishedOnPile(world, f.Tile) : null);
        }).ToList();
        var walk = here.Walk.Select(Dto).ToList();
        var tile = here.Tile.Where(v => v.Refused?.Never != true).Select(Dto).ToList();
        var carried = here.Pack.Select(Dto).ToList();
        var make = here.Make.Select(Dto).ToList();

        return new ViewDto(
            Gen: gen,
            Minute: world.Minute,
            Clock: ClockOf(world, sky),
            Feels: new FeelsDto(Math.Round(feeling.FeltF, 1), [.. feeling.Terms.Select(t => new FeelsTermDto(t.Factor, Math.Round(t.DeltaF, 1)))]),
            Vitals: Vitals(body, exposure),
            Alerts: Alerts(body, priorities, sky),
            Place: Place(),
            Fire: FireHere(),
            TorchLightTiles: Survival.Fire.TorchLightTiles(world, AgentId.Player),
            LocationFeatures: features, Walk: walk, Tile: tile, PackVerbs: carried, Make: make,
            Pack: Pack(),
            Body: BodyOf(body),
            Map: MapView.Remembered(world, _player),
            Combat: CombatOf(here, fightLines),
            Forage: ForageOf(here, features),
            Underway: underway is null ? null : UnderwayOf(underway),
            Receipt: receipt,
            Log: [.. log.TakeLast(40)],
            Outcome: Words.Code(outcome),
            Death: outcome == RunOutcome.Died ? DeathOf(body, priorities) : null);
    }

    /// The player's side panels for this person: vitals, alerts, body and pack, as they feel doing what they are doing.
    public PersonPanelDto Panel(string name, IReadOnlyList<SheetEntryDto> mind)
    {
        var p = _player;
        var feeling = Sim.Feels(world, p.Id, Sim.ActivityOf(p) ?? new Wait(p.Id));
        return new PersonPanelDto(p.Id.Value, name, Vitals(p.Body, feeling.Exposure), Alerts(p.Body, Priorities.Of(world, p.Id), Weather.At(world, world.Minute)),
            BodyOf(p.Body), Fauna.HasHands(p) ? Pack() : null, mind);
    }

    static int IndexIn(IReadOnlyList<Verb> menu, Verb v)
    {
        for (int i = 0; i < menu.Count; i++) if (ReferenceEquals(menu[i], v)) return i;
        throw new InvalidOperationException($"'{v.Label}' is shown for a thing but is not on its menu");
    }

    // ---- verbs ----

    VerbDto Dto(Verb v)
    {
        string id = $"{gen}.{_n++}";
        Verbs.Add((id, v));
        int? minutes = v.Minutes == Survival.Verbs.UntilDoneMinutes ? null : v.Minutes;
        var travel = v.Activity as Travel;
        return new VerbDto(id, v.Label, KindOf(v.Activity), minutes, v.Refused?.Reason,
            Odds: v.Odds is { } o ? OddsOf(o) : null,
            Trip: v.Trip is { } trip && travel != null ? TripOf(trip, travel, v.Risk) : null,
            Make: v.Activity is Make mk ? MakeOf(mk, v.Outcomes) : null,
            Dir: travel is null ? null : Words.Code(travel.Dir),
            Uses: v.Activity switch
            {
                StartFire f => [Load(f.Tinder, f.TinderKg), .. f.KindlingKg > 0 ? new[] { Load(Resource.Stick, f.KindlingKg) } : [], Names.Of(f.Tool)],
                AddFuel f => [Load(f.Fuel, f.Kg)],
                _ => null,
            },
            Durations: v.Durations,
            Progress: v.Progress is { } p ? new ProgressDto(p.FinishMinute, p.Why is Slowed why ? Narration.Why(why) : p.Faster is Sped sped ? Narration.Why(sped) : null) : null,
            Does: (v.Remedy, v.Activity) switch
            {
                ({ } remedy, _) => [Names.Remedy(remedy)],
                (_, Eat eat) => MealOf(eat),
                (_, Drink) when WaterSource() is { } source => [source],
                _ => null,
            },
            Resource: v.Resource?.ToString(), Gear: v.Gear,
            Variants: v.Variants is { } ways ? [.. ways.Select(w => new VariantDto(w.Label, w.Refused?.Reason, w.Minutes == Survival.Verbs.UntilDoneMinutes ? null : w.Minutes))] : null,
            CoreAfterDurationsF: v.Activity is Sleep && v.Durations is { } lengths ? [.. lengths.Select(SleptCoreF)] : null);
    }

    /// The core after sleeping here this long, as the fire, shelter, sky and wetness stand now: the forecast an NPC sleeps by.
    double SleptCoreF(int minutes) =>
        Math.Round(Sim.CoreAfterF(world, AgentId.Player, [(Activities.HoldOf<Sleep>(), _player.Tile, minutes)]), 1);

    /// What sort of thing a resource is, for the page's colour and icon: its category, or tinder.
    static string StackKind(Resource r) => Fire.Tinders.Contains(r) ? "tinder" : Words.Code(Items.Resources[r].Category);

    /// The activity's family, for the page's icons and keys. Not a vocabulary: the page acts by id.
    public static string KindOf(Activity a) => Activities.Of(a).PageKind(a);

    /// Sim's odds names their base and factors in the player's words (Names): passed on as they are.
    static OddsDto OddsOf(Odds o)
    {
        var deltas = o.Contributions;
        return new OddsDto(o.Base, o.BasePct,
            [.. o.Terms.Select((t, i) => new OddsTermDto(t.Factor, t.Op == OddsOp.Add ? "add" : "scale", t.Value, deltas[i].DeltaPct))],
            o.RawPct, o.TotalPct, o.Capped);
    }

    TripDto TripOf(TripTime t, Travel go, Odds? risk)
    {
        var to = Map.Step(_player.Tile, go.Dir);
        bool known = MapView.Explored(world, _player, to);
        return new TripDto(t.TotalMinutes, [.. t.Terms.Where(x => x.Minutes != 0).Select(x => new TripTermDto(x.Factor, x.Minutes))],
            known ? Map.Describe(M, to, world.Minute) : "unexplored ground", known,
            risk is { TotalPct: > 0 } r ? OddsOf(r) : null);
    }

    MakeDto MakeOf(Make mk, MakeOdds? odds)
    {
        var r = Recipes.Get(mk.Recipe);
        double? progress = Making.MinutesDone(world, _player, r, mk.Target) / r.Minutes;
        var offPile = Making.FromPile(world, mk);
        var materials = r.Materials.Select((m, i) => offPile[i] ? $"{Making.Words(m)} (pile)" : Making.Words(m))
            .Concat(r.Items.Select(Names.GearWords)).ToList();
        string result = r.Result.Repair is { } repair && mk.Target is { } kind ? $"{Names.Gear(kind)}, {Names.Pct(repair.RestoresPct)} of its wear made good"
            : r.Result.Gear is { } g ? Names.Gear(g) : r.Result.Resource is { } res ? (r.Result.Count > 0 || r.Result.Kg > 0 ? Names.Amount(res, r.Result.Kg, r.Result.Count) : Names.Of(res)) : r.Name;
        return new MakeDto(r.Id, Making.Label(r, mk.Target), Names.Of(r.Category), r.Minutes, materials,
            [.. r.Tools.Select(t => Names.Of(t))], [.. r.Requires.Select(q => Names.Of(q))], result,
            odds?.PlainPct ?? 1,
            odds == null ? [] : [.. odds.Outcomes.Select(o => new MakeOutcomeDto(o.Outcome.Words, o.Outcome.Kind == OutcomeKind.Succeed, o.Outcome.FailureLike, OddsOf(o.Odds)))],
            progress, mk.Target,
            r.Result.Gear is { } made ? Facts(Items.Facts(Items.Make(made))) : r.Result.Resource is { } yields ? Facts(Items.Facts(yields)) : []);
    }

    // ---- the always-on layer ----

    /// The clock and sky: the same for the player's view and the observer's.
    public static ClockDto ClockOf(World world, WeatherSample sky)
    {
        long now = world.Minute;
        var (lightAt, darkAt) = Weather.NextLightAndDark(world, now);
        return new ClockDto(Weather.DayNumber(now), Weather.MinuteOfDay(now), Names.Title(Weather.SeasonAt(now)), Names.Title(sky.Condition),
            Math.Round(sky.TemperatureF, 1), Math.Round(sky.WindMph, 1), Names.Of(sky.WindDirection),
            Math.Round(Weather.DaylightLevel(world, now), 3), Weather.MinuteOfDay(lightAt), Weather.MinuteOfDay(darkAt), Weather.MinutesUntilDark(world, now),
            Weather.MinuteOfDay(Weather.DuskAt(world, now)), Words.Code(Weather.LightPhaseAt(world, now)), Math.Round(Weather.DimLevel(world, now), 3), Names.Title(sky.Front),
            Words.Code(sky.Precipitation), Math.Round(sky.PrecipitationPct, 2));
    }

    /// Where the rest bar stands at each priority's line; it falls straight between them.
    public const double RestedAtWantPct = 0.5, RestedAtNeedPct = 0.35, RestedAtExhaustedPct = 0.15;

    public static double RestedPct(BodyState b)
    {
        var human = SpeciesTable.Of(Species.Human);
        (double Debt, double Shown)[] lines =
        [
            (Priorities.RestLineMinutes(human, Priority.None), 1), (Priorities.RestLineMinutes(human, Priority.Want), RestedAtWantPct),
            (Priorities.RestLineMinutes(human, Priority.Need), RestedAtNeedPct), (Priorities.RestLineMinutes(human, Priority.Critical), RestedAtExhaustedPct),
            (SleepDebt.FullMinutes(human), 0),
        ];
        int i = Array.FindLastIndex(lines, x => b.SleepDebtMinutes >= x.Debt);
        if (i < 0) return 1;
        if (i == lines.Length - 1) return 0;
        var (from, to) = (lines[i], lines[i + 1]);
        return from.Shown + (to.Shown - from.Shown) * (b.SleepDebtMinutes - from.Debt) / (to.Debt - from.Debt);
    }

    static VitalDto[] Vitals(BodyState b, Exposure e)
    {
        // Warmth's bar spans the core from the hypothermia line's far side (90F) to normal.
        double warmth = Math.Clamp((b.CoreTempF - 90.0) / (Body.BaseCoreTempF - 90.0), 0, 1);
        bool warming = e.Warmth.PitHeatF + e.Warmth.AirHeatF > 1;
        return
        [
            new("warmth", warmth, [$"Body {b.CoreTempF:0.0}°F{(warming ? ", by a fire" : "")}"]),
            new("food", Math.Clamp(b.CaloriesPct, 0, 1), [$"{b.CaloriesKcal:0} kcal in the stomach", $"Fat {b.FatKg:0.0} kg", $"Muscle {b.MuscleKg:0.0} kg"]),
            new("water", Math.Clamp(b.HydrationPct, 0, 1), [$"{b.HydrationMl / 1000:0.0} L"]),
            new("rest", RestedPct(b), [], RestedAtWantPct, RestedAtNeedPct),
            new("company", Math.Clamp(b.CompanyPct, 0, 1), [], Priorities.CompanyWantPct, Priorities.CompanyNeedPct),
            new("vitality", Body.Vitality(b), VitalityWords(b)),
        ];
    }

    /// What holds vitality where it is: the lowest of breath, blood and consciousness.
    static string[] VitalityWords(BodyState b)
    {
        var (function, pct) = Body.VitalityLimit(b);
        string held = pct >= 1 ? "Breath, blood and consciousness whole" : $"Held down by {Names.Of(function)}, at {Names.Pct(pct)}";
        return Deprivations.Has(b, Deprivation.Thirsty) ? [held, "Thirst thins the blood"] : [held];
    }

    /// Only what is past a line, by danger (ui-design §Alerts). Mild stages are the bar's colour, not a chip.
    List<AlertDto> Alerts(BodyState b, StatPriorities priorities, WeatherSample sky)
    {
        var list = new List<AlertDto>();
        if (priorities.Warmth == Priority.Critical)
            list.Add(new("hypothermia", "Hypothermia", "danger", 90, "ui/temperature", [$"Body {b.CoreTempF:0.0}°F", "Get to a fire now"]));
        else if (b.Effects.FirstOrDefault(x => x.Kind == EffectKind.Shivering && x.Severity > 0.05) is { } shiver)
            list.Add(new("shivering", "Shivering", "cold", 60, "ui/temperature", [$"Body {b.CoreTempF:0.0}°F", "Stops by a fire"]));
        if (Bleeding.IsBleeding(b))
            list.Add(new("bleeding", "Bleeding", "danger", 85, "ui/blood", [$"Blood {Names.Pct(b.BloodPct)}"]));
        if (b.Effects.FirstOrDefault(x => x.Kind == EffectKind.Wet && x.Severity >= 0.2) is { } wet)
            list.Add(new("wet", "Wet", "cold", 55, "ui/water", [$"Soaked {Names.Pct(wet.Severity)}", "Dries by a fire; freezes in the cold"]));
        if (priorities.Water == Priority.Critical) list.Add(new("dehydrated", "Dehydrated", "danger", 80, "ui/water", ["Drink, or melt snow by a fire"]));
        if (priorities.Food == Priority.Critical) list.Add(new("starving", "Starving", "danger", 70, "ui/food", ["Your body is burning muscle"]));
        if (priorities.Rest == Priority.Critical) list.Add(new("exhausted", "Exhausted", "danger", 65, "ui/energy", ["You will collapse soon"]));
        if (Body.Lonely(b) > 0) list.Add(new("lonely", "Lonely", "warn", 15, "ui/company", [$"Company {Names.Pct(b.CompanyPct)}", "Sleep is less restful"]));
        foreach (var (function, v) in BodyReadOut.Of(b))
        {
            if (function is not (BodyFunction.Moving or BodyFunction.Manipulation or BodyFunction.Sight)) continue;
            string name = function.ToString();
            if (v < 0.9 && b.Effects.All(x => x.Kind != EffectKind.Shivering)) // shivering's cost is its own chip
                list.Add(new("impaired-" + name.ToLowerInvariant(), $"{name} impaired", "warn", 40, "ui/capacities",
                    [$"{name} {Names.Pct(v)}", .. BodyReadOut.ImpairedBy(b, function).Where(c => c.Pct < 0.995).Select(c => $"{Names.Title(c.Cause)} {Names.Pct(c.Pct)}")]));
        }
        if (Items.EncumbrancePct(_player) > 1)
            list.Add(new("overloaded", "Overloaded", "warn", 35, "ui/backpack", [$"{Items.CarriedKg(_player):0.0} kg carried, clothes included", "Moving slower"]));
        foreach (var (id, s) in Memories.Seen(world, _player))
            if (Fauna.IsPredator(s.Species) && world.Minute - s.Minute <= NearbyMinutes
                && MapGen.Manhattan(s.Tile, _player.Tile) <= NearbyTiles)
            {
                list.Add(new("predator-" + id.Value, $"{Names.Title(s.Species)} nearby", "danger", 75, Words.SpeciesIcon(s.Species),
                    [$"{s.Count} seen {Ago(world.Minute - s.Minute)}", "A fire keeps it off"]));
                break; // one chip for the nearest threat is enough
            }
        var gear = (Items.PackOf(_player)?.Gear ?? []).Concat(_player.Body.Worn).Where(g => g.MaxDurability > 0 && Items.ConditionPct(g) < 0.2).ToList();
        if (gear.Count > 0)
            list.Add(new("gear", "Gear failing", "warn", 20, "ui/gear", [.. gear.Select(g => $"{Items.Def(g).Name} {Names.Pct(Items.ConditionPct(g))}")]));
        return [.. list.OrderByDescending(a => a.Rank)];
    }

    PlaceDto Place()
    {
        var t = _player.Tile;
        return new PlaceDto(Map.Describe(M, t, world.Minute), Names.Cap(Names.TerrainOf(M, t, world.Minute)), t.X, t.Y, t == Memories.CampOf(world, _player), Map.IsDark(M, t), Map.DiscoveryText(world, t));
    }

    FireDto? FireHere()
    {
        if (Fire.PitAt(world, _player.Tile) is not FireId id) return null;
        return FireOf(world, world.Fires[id]);
    }

    public static FireDto FireOf(World world, FireState f)
    {
        var phase = Fire.Phase(f);
        IEnumerable<FireFuelDto> Of(IEnumerable<KeyValuePair<Resource, double>> kgs, bool burning) =>
            kgs.Where(x => x.Value > 0.001).Select(x => new FireFuelDto(Names.Title(x.Key), Math.Round(x.Value, 2), burning, Math.Round(Fire.FuelHours(x.Key, x.Value), 2)));
        return new FireDto(Names.Title(phase), Fire.Burns(phase), Math.Round(Fire.HoursItWillBurn(world, f), 2), Math.Round(Fire.TemperatureF(f)), Math.Round(f.CharcoalKg, 2),
            [.. Of(f.BurningKg, true), .. Of(f.UnburnedKg, false)], Math.Round(Fire.EmberHoursLeft(f), 2));
    }

    /// What an activity would take from the pack, in words: the whole pieces it would move, or the amount.
    string Load(Resource r, double kg) => Items.PackOf(_player) is { } pack
        ? Names.Amount(r, Items.WouldMoveKg(pack, r, kg), Items.WouldMovePieces(pack, r, kg)) : Names.Kg(kg, r);

    static IReadOnlyList<FactDto> Facts(IEnumerable<Fact> facts) => [.. facts.Select(f => new FactDto(f.Label, f.Value))];

    PackDto Pack()
    {
        var pack = Items.PackOf(_player) ?? new Inventory();
        var water = Items.WaterIn(pack);
        string? Holds(Gear g) => water.FirstOrDefault(x => ReferenceEquals(x.Container, g)) is { Container: not null } held
            ? Names.WaterHeld(held.Liters, Items.Def(g).WaterLiters) : null;
        GearDto G(Gear g) => new(g.Kind, Items.Def(g).Name, Items.ConditionPct(g), Items.Def(g).Slot is EquipSlot slot ? Names.Title(slot) : null,
            Math.Round(Items.WeightKg(g), 2), Words.Code(Items.Def(g).Category), Facts(Items.Facts(g)), Holds(g));
        return new PackDto(Math.Round(Items.PackLoadKg(pack), 2), Items.CapacityKg(pack),
            [.. Items.Totals(pack).Where(x => x.Kg > 0.001).Select(x => new StackDto(x.Resource.ToString(), Names.Title(x.Resource), Math.Round(x.Kg, 2), Names.Held(pack, x.Resource),
                StackKind(x.Resource), Facts(Items.Facts(x.Resource))))],
            [.. pack.Gear.Select(G)], [.. _player.Body.Worn.Select(G)],
            [.. (pack.Projects ?? []).Select(p => new ProjectDto(p.Recipe, Making.Label(Recipes.Get(p.Recipe), p.Target),
                Math.Clamp(p.MinutesDone / Recipes.Get(p.Recipe).Minutes, 0, 1)))]);
    }

    BodyDto BodyOf(BodyState b)
    {
        var shown = BodyReadOut.Of(b);
        var skills = _player.Mind.Skills;
        return new BodyDto(Math.Round(b.CoreTempF, 1), b.BloodPct, Math.Round(b.CaloriesKcal), Math.Round(b.HydrationMl), RestedPct(b),
            [.. Deprivations.Of(b).Where(d => d.Severity > 0.01).Select(d => new EffectDto(Names.Title(d.Kind), Math.Round(d.Severity, 2), [])), .. EffectsOf(b)],
            [.. shown.Where(c => c.Pct < 0.995).Select(c => new BodyFunctionDto(Names.Title(c.Function), Math.Round(c.Pct, 3)))],
            [.. b.Regions.SelectMany(r => r.Injuries.Select(i => new InjuryDto(Names.Injury(b, r, i), Words.Code(i.Kind), i.By?.What, i.Dealt, Math.Round(r.SeverityOf(i), 2))))],
            [.. skills.Where(s => s.Value.Level > 0).Select(s => new SkillDto(Names.Title(s.Key), s.Value.Level))],
            Clothing(b));
    }

    public static ClothingDto Clothing(BodyState b) =>
        new(Math.Round(b.ClothingHeatBufferPct, 3), Math.Round(Body.ClothingHeatCapacityF(b.ClothingWeightKg), 2), Math.Round(b.ClothingClo, 2));

    static IEnumerable<EffectDto> EffectsOf(BodyState b) =>
    [
        .. b.Effects.Where(e => e.Severity > 0.01 && (e.Kind != EffectKind.Wet || e.Severity >= Body.WetOver)).Select(e => new EffectDto(Names.Title(e.Kind), Math.Round(e.Severity, 2), EffectLines(b, e))),
        .. Bleeding.Level(b) is var bleeding and > 0.01 ? [new EffectDto("Bleeding", Math.Round(bleeding, 2), [$"Blood {Names.Pct(b.BloodPct)}"])] : Array.Empty<EffectDto>(),
    ];

    /// What an effect does now, for its tooltip as the old effects panel's: each body function it takes, the body heat and
    /// healing it adds, the core and water it moves an hour, then how long a draught's holds and whether it needs treating.
    static IReadOnlyList<string> EffectLines(BodyState b, BodyEffect e)
    {
        var x = Effects.ImpactsOf(b, e);
        static string Signed(double v, string format) => (v > 0 ? "+" : "−") + Math.Abs(v).ToString(format, CultureInfo.InvariantCulture);
        static bool Shown(double share) => Math.Abs(share) >= 0.005;
        return
        [
            .. BodyReadOut.TakenBy(b, e).Where(f => Shown(f.Delta)).Select(f => $"{Names.Title(f.Function)} {Signed(f.Delta * 100, "0")}%"),
            .. Shown(x.MetabolicHeatDelta) ? [$"Body heat {Signed(x.MetabolicHeatDelta * 100, "0")}%"] : Array.Empty<string>(),
            .. Shown(x.HealingDelta) ? [$"Healing {Signed(x.HealingDelta * 100, "0")}%"] : Array.Empty<string>(),
            .. Math.Abs(x.CoreTempFPerHour) >= 0.05 ? [$"Core {Signed(x.CoreTempFPerHour, "0.0")}°F an hour"] : Array.Empty<string>(),
            .. Math.Abs(x.WaterMlPerHour) >= 0.5 ? [$"Water {Signed(x.WaterMlPerHour, "0")} ml an hour"] : Array.Empty<string>(),
            .. e.MinutesLeft is double left ? [$"{Names.Hours(left / 60)} left"] : Array.Empty<string>(),
            .. e.RequiresTreatment ? ["Needs treatment"] : Array.Empty<string>(),
        ];
    }

    /// A fight's wounds answer for the blood they let (BodySurvival's bleed), so a cause with an attacker is either the
    /// blood they cost (Body.BledOut: too little left to stay conscious, whatever struck last) or the wounds themselves. Deprivations stay out of the effects: the needs say them, with values.
    DeathDto DeathOf(BodyState b, StatPriorities priorities)
    {
        var cause = b.DeathCause ?? Body.UnnamedInjuries;
        string what = cause.Who != null ? (Body.BledOut(b) ? BloodLoss : Wounds)
            : cause == Body.UnnamedInjuries ? Wounds : Names.Cap(cause.What);
        var needs = new List<FactDto>();
        if (Priorities.CorePriority(b.CoreTempF, seeingTo: false) >= Priority.Need) needs.Add(new("Core temperature", $"{b.CoreTempF:0.0}°F"));
        if (Priorities.WaterPriority(b.HydrationPct, seeingTo: false, lightLeftHours: 0) >= Priority.Need) needs.Add(new("Hydration", Names.Pct(b.HydrationPct)));
        if (priorities.Food >= Priority.Need)
        {
            needs.Add(new("Calories", $"{b.CaloriesKcal:0} kcal"));
            needs.Add(new("Fat", $"{b.FatKg:0.0} kg"));
        }
        if (b.BloodPct < Priorities.HealthNeedBloodPct) needs.Add(new("Blood", Names.Pct(b.BloodPct)));
        long at = b.DiedMinute ?? world.Minute;
        return new DeathDto(what, cause.Who != null ? cause.What : null, [.. Names.Injuries(b, dressingHours: false)], [.. EffectsOf(b)], needs,
            Map.Describe(M, _player.Tile, at), Weather.DayNumber(at), Weather.MinuteOfDay(at));
    }

    const string BloodLoss = "Blood loss", Wounds = "Wounds";

    // ---- the fight ----

    /// The fight's moves are the verbs' (Here.Fight): facing an enemy goes with that enemy, Move with the grid.
    CombatDto? CombatOf(Here here, IReadOnlyList<LogDto> lines)
    {
        if (Combat.EncounterOf(world, AgentId.Player) is not { } enc) return null;
        var me = Combat.UnitOf(enc, AgentId.Player);
        var units = enc.Units.Select((u, i) =>
        {
            var agent = world.Agent(u.Agent);
            var body = Combat.BodyOf(world, u);
            string name = u.Agent == AgentId.Player ? "You" : Names.Title(agent.Species);
            return new UnitDto(i, u.Team, Words.SpeciesIcon(agent.Species), name, u.Position.X, u.Position.Y, u.InField, Combat.IsPlayer(u),
                Words.Of(Combat.StateOf(world, u)), Condition(body, agent.Species), u.Weapon is { } w ? Items.Def(w).Name : null);
        }).ToList();
        var facing = Combat.TargetOf(enc, me);
        double distance = facing != null ? me.Position.DistanceTo(facing.Position) : 0;
        int? target = facing != null ? enc.Units.IndexOf(facing) : null;
        var faces = new Dictionary<int, VerbDto>();
        var actions = new List<VerbDto>();
        double moveM = 0;
        foreach (var v in here.Fight)
        {
            string id = $"{gen}.{_n++}";
            CombatVerbs.Add((id, v));
            var move = (Fight)v.Activity;
            if (move.Target is int i) faces[i] = new VerbDto(id, v.Label, "fight", 1, v.Refused?.Reason, Icon: Words.FightIcon(move.Action));
            else if (v.Variants is { } cells)
            {
                // Move is made by choosing a cell: open while any cell is, as far as the farthest.
                var open = cells.Where(c => c.Refused == null).ToList();
                moveM = open.Count == 0 ? 0 : Math.Floor(open.Max(c => me.Position.DistanceTo(((Fight)c.Activity).To!.Value)));
                actions.Add(new VerbDto(id, v.Label, "fight-move", 1, open.Count > 0 ? null : cells.FirstOrDefault()?.Refused?.Reason ?? v.Refused?.Reason, Icon: Words.FightIcon(move.Action)));
            }
            else actions.Add(new VerbDto(id, v.Label, "fight", 1, v.Refused?.Reason, Icon: Words.FightIcon(move.Action)));
        }
        var targets = Combat.Targets(world, enc, me)
            .Select(t => new TargetDto(t.Index, units[t.Index].Name, Math.Round(t.DistanceM, 1), t.Facing, faces[t.Index])).ToList();
        var chase = Combat.ChaseOffer(world, enc, me) is var (fleer, odds)
            ? new ChaseDto(enc.Units.IndexOf(fleer), units[enc.Units.IndexOf(fleer)].Name, Math.Round(odds.Pct, 2), Math.Round(odds.Seconds), Math.Round(odds.PursuerMetres))
            : null;
        return new CombatDto(Combat.MapSize, enc.Rounds, units, actions, Words.Of(Combat.ZoneOf(distance)), Math.Round(distance, 1), target,
            moveM, targets, chase, lines);
    }

    static string Condition(BodyState b, Species species)
    {
        if (!Body.IsAlive(b)) return "dead";
        double v = Math.Min(Body.Fitness(b, species), Body.Vitality(b)); // a dying body reads near death however it moves
        return v > 0.9 ? "unhurt" : v > 0.65 ? "wounded" : v > 0.35 ? "badly hurt" : "near death";
    }

    /// What an Eat verb's portion weighs and gives, before digestion takes its share: "0.5 kg", "250 kcal", "+100 ml water".
    static List<string> MealOf(Eat eat)
    {
        var def = Items.Resources[eat.Food];
        double ml = eat.Kg * def.HydrationMlPerKg;
        List<string> lines = [Names.Measure(eat.Food, eat.Kg), $"{eat.Kg * def.KcalPerKg:0} kcal"];
        if (Math.Abs(ml) >= 1) lines.Add($"{ml:+0;-0} ml water");
        return lines;
    }

    /// Where a drink here comes from, by what Work would take. Null with none.
    string? WaterSource()
    {
        if (Items.PackOf(_player) is not { } pack || Work.DrinkTakes(world, _player, pack, Work.MaxDrinkLiters) is not { } drink) return null;
        string ice = drink.IceKg > 0 ? $"; {Names.Measure(Resource.Water, drink.IceKg)} of the drink is ice" : "";
        double standingM = Ground.Underfoot(world, _player.Tile).DrinkableWaterM;
        return drink.From switch
        {
            Work.DrinksFrom.Pack => $"from {Names.YourWaterContainers(Items.WaterContainers(pack))}, {Names.Measure(Resource.Water, Items.Have(pack, Resource.Water))} left",
            Work.DrinksFrom.Here => Work.HasOpenWater(world, _player.Tile) ? "open water here" : $"standing water, {standingM * 100:0} cm deep",
            Work.DrinksFrom.Fire => $"the water at the fire, {Names.Measure(Resource.Water, Stations.WaterHereKg(world, _player))}",
        } + ice;
    }

    /// The forage ground's screen, read off the forage feature's verbs (Verbs.At) and the player's memory.
    ForageDto? ForageOf(Here here, List<LocationFeatureDto> features)
    {
        for (int i = 0; i < here.LocationFeatures.Count; i++)
        {
            var f = here.LocationFeatures[i];
            if (f.LocationFeature.Kind != LocationFeatureKind.Pool) continue;
            var id = new PoolId(f.LocationFeature.Tile, f.LocationFeature.Index);
            if (Pools.Def(world, id) is not ForagePool def) continue;
            var menu = features[i].Menu;
            string VerbOf(Func<Activity, bool> which) => menu[f.Menu.ToList().FindIndex(v => which(v.Activity))].Id;
            var foci = Pools.Foci(def).Select(x => new FocusDto(Names.Of(x.Focus), x.Hint,
                VerbOf(a => a is Gather g && g.Focus == x.Focus))).ToList();
            bool foraged = Memory.Of(_player).Places.GetValueOrDefault(id.Tile)?.Foraged == true;
            return new ForageDto(foraged ? Pools.QualityWord(Pools.ForageDensity(world, id)) : null, Pools.SearchEffort(world, AgentId.Player, id.Tile),
                foci, VerbOf(a => a is WalkAbout), OddsOf(Work.ForageYield(world, _player)));
        }
        return null;
    }

    UnderwayDto UnderwayOf(GameHost.Underway underway)
    {
        int? total = underway.Budget;
        if (underway.Activity is Travel && _player.Crossing is { } c && Traversal.MinutesLeft(world, _player) is int left) total = c.ElapsedMinutes + left;
        else if (underway.Activity is Travel && underway.Finished) total = underway.Done;
        if (underway.Activity is Make mk && Items.PackOf(_player) is { } pack && Making.MinutesDone(world, _player, Recipes.Get(mk.Recipe), mk.Target) is double done)
        {
            var r = Recipes.Get(mk.Recipe);
            double rate = Making.WorkPerMinute(world, _player, pack, r);
            if (rate > 0) total = underway.Done + (int)Math.Ceiling((r.Minutes - done) / rate);
        }
        if (underway.Activity is Gather g && !underway.Finished && Work.StockMinutesLeft(world, _player, g) is int stockLeft) total = Math.Min(total ?? int.MaxValue, underway.Done + stockLeft);
        var session = underway.Session;
        var finds = session != null && Work.IsForage(world, session)
            ? session.Finds.GroupBy(x => x.Resource).OrderBy(g => g.Min(x => x.Minute))
                .Select(g => new FindDto(g.Key.ToString(), Names.Of(g.Key), StackKind(g.Key), g.Count(), Math.Round(g.Sum(x => x.Kg), 2), Items.IsDiscrete(g.Key) ? $"×{g.Count()}" : Names.Measure(g.Key, g.Sum(x => x.Kg)))).ToList()
            : null;
        return new UnderwayDto(underway.Label, underway.Kind, underway.Done, total, underway.Finished, underway.Outcome, underway.Reason, underway.From.X, underway.From.Y, underway.Dir is { } dir ? Words.Code(dir) : null,
            finds);
    }

    static string Ago(long minutes) => minutes < 60 ? $"{minutes} min ago" : $"{minutes / 60} h ago";
}
