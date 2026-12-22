using System.Text;
using System.Text.Json;

namespace Survival.Web.Tests;

/// The host boundary, headless: what the page relies on. Oracles come from ui-design's Phase 5
/// gate and from Sim's own contracts, not from the view code.
public class GameHostTests(Xunit.Abstractions.ITestOutputHelper output)
{
    const int Seed = 1, CalmSeed = 2;

    static ViewDto Parse(string json) => JsonSerializer.Deserialize(json, HostJson.Default.ViewDto)!;

    static IEnumerable<VerbDto> AllVerbs(ViewDto v) =>
        v.LocationFeatures.SelectMany(t => t.Menu).Concat(v.Walk).Concat(v.Tile).Concat(v.PackVerbs).Concat(v.Make);

    static string Act(GameHost h, string verbId) => h.Act($$"""{"verb":"{{verbId}}"}""");

    /// Starts a verb and advances it in chunks to the end, as the page does. Returns the last view; a receipt is in one
    /// chunk's view only, so each shown along the way goes into receipts.
    static ViewDto Run(GameHost h, VerbDto verb, int chunk = 10, List<ReceiptDto>? receipts = null)
    {
        var v = Parse(Act(h, verb.Id));
        if (v.Receipt != null) receipts?.Add(v.Receipt);
        for (int i = 0; v.Underway is { Finished: false } && i < 10_000; i++)
        {
            v = Parse(h.Act($$"""{"advance":{{chunk}}}"""));
            if (v.Receipt != null) receipts?.Add(v.Receipt);
        }
        Assert.True(v.Underway!.Finished, $"{verb.Label} never finished");
        return v;
    }

    /// Waits, as the page offers it, until done holds. Returns each wait's last view.
    static List<ViewDto> WaitUntil(GameHost h, Func<ViewDto, bool> done)
    {
        var views = new List<ViewDto>();
        var v = Parse(h.View());
        for (int i = 0; i < 24 && !done(v); i++) views.Add(v = Run(h, Find(v, x => x.Kind == "wait", "wait")));
        Assert.True(done(v), $"still not done after {views.Count} waits");
        return views;
    }

    static VerbDto Find(ViewDto v, Func<VerbDto, bool> match, string what) =>
        AllVerbs(v).FirstOrDefault(match) ?? throw new Xunit.Sdk.XunitException($"No verb {what} in: {string.Join(", ", AllVerbs(v).Select(x => x.Label))}");

    /// The Tribe page's job menu, as the band's view carries it, and the player's "Would you...?" offer the same jobs under the same
    /// labels: a build once for each thing it may make, the page's second choice.
    [Fact]
    public void The_tribe_page_and_would_you_offer_the_same_jobs_by_the_same_labels()
    {
        var band = JsonSerializer.Deserialize(new BandHost().New(Seed), HostJson.Default.BandViewDto)!;
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(h.View());
        var wouldYou = v.LocationFeatures.SelectMany(t => t.Menu).Single(x => x.Kind == "work");

        var page = band.Jobs.SelectMany(j => j.Choices.Count == 0 ? [j.Label] : j.Choices.Select(c => $"{j.Label} {Names.A(Names.Lower(c.Name))}")).ToList();
        // "Would you...?" names each job's amount after a colon: its default, then twice that.
        var offered = wouldYou.Variants!.Select(x => x.Label.Split(':')[0]).Distinct();

        Assert.Equal(page, offered);
        Assert.Contains(band.Jobs, j => j.Id == "build" && j.Choices.Any(c => c.Id == "lean_to"));
        // Its default is the store full for everyone who keeps the asker's camp: the player and the companion.
        Assert.Contains(wouldYou.Variants!, x => x.Label == "Fetch water: " + AskableJobs.Amount(2 * Npc.WaterStockL, "L"));
    }

    /// The companion at camp offers the proposals: each, taken, ends at once with its answer as a line in the log.
    [Fact]
    public void The_companion_offers_give_ask_and_come_with_me_and_answers_each_in_the_log()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        static LocationFeatureDto Person(ViewDto v) => v.LocationFeatures.Single(t => t.Kind == "agent" && t.Menu.Any(x => x.Kind == "together" || x.Kind == "part"));
        static LogDto Answer(ViewDto v, string icon) => v.Log.Last(l => l.Icon == icon);
        var v = Parse(h.View());

        v = Run(h, Person(v).Menu.First(x => x.Kind == "give" && x.Refused == null));
        Assert.StartsWith("You give ", Answer(v, "ui/give").Text);

        v = Run(h, Person(v).Menu.Single(x => x.Label == "Ask for water"));
        Assert.Contains(v.Log.TakeLast(2), l => l.Icon == "ui/ask" && l.Text.Contains("refuses you water") || l.Icon == "ui/give" && l.Text.Contains("gives you"));

        v = Run(h, Person(v).Menu.Single(x => x.Kind == "together"));
        Assert.EndsWith("agrees to come with you.", Answer(v, "ui/together").Text);

        v = Run(h, Person(v).Menu.Single(x => x.Kind == "part"));
        Assert.EndsWith("go separate ways.", Answer(v, "ui/part").Text);
        Assert.Contains(Person(v).Menu, x => x.Kind == "together");
    }

    /// A thirsty companion asks the player: the line in the log, once, and the give named for it at the head of its menu.
    [Fact]
    public void A_thirsty_companion_asks_and_its_menu_leads_with_the_give()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "asked"));

        Assert.Single(v.Log, l => l.Icon == "ui/ask" && l.Text.EndsWith("asks if you can spare some water."));
        var person = v.LocationFeatures.Single(t => t.Kind == "agent" && t.Menu.Any(x => x.Kind == "together" || x.Kind == "part"));
        Assert.Equal($"Give {person.Name} water", person.Menu[0].Label);
    }

    /// The fire's menu offers carried raw meat cooked or smoked, each by its recipe's name, then Take once it is cooked.
    [Fact]
    public void The_fire_menu_puts_meat_on_and_takes_it_cooked()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        // A hungry companion would take the meat off the fire, anyone's to take, before the player could.
        foreach (var other in w.Agents.Values.Where(a => (!a.Mind.FromInput && a.Species == Species.Human)).Select(a => a.Id).ToList()) Agents.Remove(w, other);
        var me = w.Agent(AgentId.Player);
        if (Fire.PitAt(w, me.Tile) == null)
            w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = me.Tile };
        var pit = w.Fires[Fire.PitAt(w, me.Tile)!.Value];
        pit.BurningKg[Resource.BirchFirewood] = 5;
        Items.AddPiece(Items.Pack(w, AgentId.Player), Resource.RawMeat, 0.4);
        static IReadOnlyList<VerbDto> FireMenu(ViewDto v) => v.LocationFeatures.Single(t => t.Kind == "fire").Menu;

        var putOns = FireMenu(Parse(h.View())).Where(x => x.Kind == "puton").ToList();
        Assert.Equal(["Cook meat", "Smoke meat"], putOns.Select(x => x.Label));
        Run(h, putOns.Single(x => x.Label == "Cook meat"));
        var back = FireMenu(Parse(h.View())).Single(x => x.Kind == "takeback");
        Assert.Null(back.Refused);
        WaitUntil(h, v => FireMenu(v).Any(x => x.Kind == "take"));
        var take = FireMenu(Parse(h.View())).Single(x => x.Kind == "take");
        Run(h, take);
        Assert.Equal(0.4, Items.Have(Items.Pack(w, AgentId.Player), Resource.CookedMeat), 9);
    }

    static GameHost AtABurningFire()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var me = w.Agent(AgentId.Player);
        if (Fire.PitAt(w, me.Tile) == null)
            w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = me.Tile };
        w.Fires[Fire.PitAt(w, me.Tile)!.Value].BurningKg[Resource.BirchFirewood] = 5;
        return h;
    }

    static IReadOnlyList<VerbDto> FireMenuOf(ViewDto v) => v.LocationFeatures.Single(t => t.Kind == "fire").Menu;

    /// The clothing reaches the body's view as the sim holds it: its heat store's share full, what it holds when full, and
    /// its insulation, so the page can draw the one clothing bar and its tip.
    [Fact]
    public void The_body_view_carries_the_clothing_heat_store_its_capacity_and_insulation()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var body = h.World.Agent(AgentId.Player).Body;
        body.ClothingHeatBufferPct = 0.42;
        var clothing = Parse(h.View()).Body.Clothing;
        Assert.Equal(0.42, clothing.Pct, 3);
        Assert.True(body.ClothingWeightKg > 0);
        Assert.Equal(Body.ClothingHeatCapacityF(body.ClothingWeightKg), clothing.CapacityF, 2);
        Assert.True(body.ClothingClo > 0);
        Assert.Equal(body.ClothingClo, clothing.Clo, 2);
    }

    /// With no snow on the tile the fire's menu does not offer melting it.
    [Fact]
    public void The_fire_menu_offers_no_melting_where_no_snow_lies()
    {
        var h = AtABurningFire();
        Assert.Equal(0, Ground.Within(h.World, h.World.Agent(AgentId.Player).Tile).SnowDepthM);
        Assert.DoesNotContain(FireMenuOf(Parse(h.View())), x => x.Label == "Melt snow");
    }

    /// The fire's menu sets snow melting, needing nothing carried, and Take collects the water.
    [Fact]
    public void The_fire_menu_sets_snow_melting_and_takes_the_water()
    {
        var h = AtABurningFire();
        var w = h.World;
        Snow(w, w.Agent(AgentId.Player).Tile, 0.5);
        double before = Items.Have(Items.Pack(w, AgentId.Player), Resource.Water);

        Run(h, FireMenuOf(Parse(h.View())).Single(x => x.Label == "Melt snow"));
        Assert.Null(FireMenuOf(Parse(h.View())).Single(x => x.Label == "Stop: melt snow").Refused);
        var waits = WaitUntil(h, v => FireMenuOf(v).Any(x => x.Kind == "take"));
        Assert.Contains(waits.SelectMany(v => v.Log), l => l.Text == "1 L water waits at the fire.");
        var waited = waits[^1];
        var take = FireMenuOf(waited).Single(x => x.Kind == "take");
        Assert.Matches(@"^Take [\d.]+ L water$", take.Label);
        var took = Run(h, take);
        Assert.True(Items.Have(Items.Pack(w, AgentId.Player), Resource.Water) >= before + 1 - 1e-9);
        Assert.Contains(took.Pack.Stacks, s => s.Resource == "Water" && s.Amount.EndsWith(" L water", StringComparison.Ordinal));
    }

    /// How it is going, as the page shows it: the finish on the menu, the line in the log, the mark on the tile.
    [Fact]
    public void Meat_on_the_fire_shows_its_finish_then_the_log_says_it_is_done_and_the_tile_is_marked_working_then_ready()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        // A hungry companion would take the meat off the fire, anyone's to take, before the player could.
        foreach (var other in w.Agents.Values.Where(a => (!a.Mind.FromInput && a.Species == Species.Human)).Select(a => a.Id).ToList()) Agents.Remove(w, other);
        var me = w.Agent(AgentId.Player);
        if (Fire.PitAt(w, me.Tile) == null)
            w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = me.Tile };
        w.Fires[Fire.PitAt(w, me.Tile)!.Value].BurningKg[Resource.BirchFirewood] = 5;
        Items.AddPiece(Items.Pack(w, AgentId.Player), Resource.RawMeat, 0.4);
        static IReadOnlyList<VerbDto> FireMenu(ViewDto v) => v.LocationFeatures.Single(t => t.Kind == "fire").Menu;
        string? Mark(ViewDto v) => v.Map.Places.SingleOrDefault(p => (p.X, p.Y) == (me.Tile.X, me.Tile.Y))?.Station;

        var v = Run(h, FireMenu(Parse(h.View())).Single(x => x.Kind == "puton" && x.Label == "Cook meat"));
        long setAt = v.Minute - 1;
        Assert.Equal(setAt + 15, FireMenu(v).Single(x => x.Kind == "takeback").Progress!.FinishMinute);
        Assert.Equal("working", Mark(v));
        PlaceMarkDto Place(ViewDto x) => x.Map.Places.Single(p => (p.X, p.Y) == (me.Tile.X, me.Tile.Y));
        Assert.Equal(("Raw meat", "ui/meat"), (Place(v).StationWhat, Place(v).StationIcon));

        var waits = WaitUntil(h, x => Mark(x) == "ready");
        v = waits[^1];
        Assert.Equal(("Cooked meat", "ui/meat"), (Place(v).StationWhat, Place(v).StationIcon));
        var done = Assert.Single(waits.SelectMany(x => x.Log).Distinct(), l => l.Text == "1 cut of cooked meat is done at the fire.");
        Assert.Equal(setAt + 15, done.Minute);
        Assert.Equal("ready", Mark(v));

        v = Run(h, FireMenu(v).Single(x => x.Kind == "take"));
        Assert.Null(Mark(v));
    }

    /// The page offers the rack's build in the Make drawer and the rack's menu among the location features.
    [Fact]
    public void The_page_builds_a_curing_rack_and_puts_meat_on_it()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var pack = Items.Pack(w, AgentId.Player);
        for (int i = 0; i < 4; i++)
        {
            Items.AddPiece(pack, Resource.BirchBranch, 2);
            Items.AddPiece(pack, Resource.Stick, 0.3);
        }
        Items.AddPiece(pack, Resource.Rope, 0.2);
        Items.AddPiece(pack, Resource.RawMeat, 0.5);
        var me = w.Agent(AgentId.Player);
        string? Mark(ViewDto v) => v.Map.Places.SingleOrDefault(p => (p.X, p.Y) == (me.Tile.X, me.Tile.Y))?.Station;

        var build = Parse(h.View()).Make.Single(x => x.Label == "Build a curing rack");
        Assert.Equal("build", build.Kind);
        Assert.Null(build.Refused);
        var v = Run(h, build);
        var rack = Assert.Single(v.LocationFeatures, t => t.Kind == "rack");
        Assert.Equal("curing rack", rack.Name);
        v = Run(h, rack.Menu.Single(x => x.Kind == "puton"));
        // The seeded sky and the camp set the rate: the page shows the sim's own forecast.
        var simFinish = Verbs.At(w, AgentId.Player).LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Rack)
            .Menu.Single(x => x.Activity is TakeBack).Progress!.FinishMinute;
        Assert.Equal(simFinish, v.LocationFeatures.Single(t => t.Kind == "rack").Menu.Single(x => x.Kind == "takeback").Progress!.FinishMinute);
        Assert.Equal("working", Mark(v));
    }

    /// An input that would come off the tile's pile says so; the rest come from the pack.
    [Fact]
    public void The_make_drawer_marks_an_input_taken_from_the_pile()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        // The companion setting out would put its own sticks on this pile meanwhile.
        foreach (var other in w.Agents.Values.Where(a => (!a.Mind.FromInput && a.Species == Species.Human)).Select(a => a.Id).ToList()) Agents.Remove(w, other);
        var me = w.Agent(AgentId.Player);
        var pack = Items.Pack(w, AgentId.Player);
        pack.Pieces.Remove(Resource.Stick);
        for (int i = 0; i < 4; i++)
        {
            Items.AddPiece(pack, Resource.BirchBranch, 2);
            Items.AddPiece(Items.PileAt(w, me.Tile), Resource.Stick, 0.3);
        }
        Items.AddPiece(pack, Resource.Rope, 0.2);

        var build = Parse(h.View()).Make.Single(x => x.Label == "Build a curing rack");
        Assert.Null(build.Refused);
        var materials = build.Make!.Materials;
        Assert.Contains("4 sticks (pile)", materials);
        Assert.DoesNotContain(materials, m => m.Contains("branches") && m.EndsWith("(pile)", StringComparison.Ordinal));
        Assert.Contains("1 rope", materials);
        Run(h, build);
        Assert.Equal(0, Items.Count(w.Tiles.GetValueOrDefault(me.Tile)?.Pile ?? new Inventory(), Resource.Stick));
    }

    [Fact]
    public void A_new_game_lists_the_tiles_verbs_with_ids_and_the_four_walks()
    {
        var v = Parse(new GameHost().NewGame(Seed));
        Assert.Equal("surviving", v.Outcome);
        Assert.Equal(10, Assert.Single(v.Tile, x => x.Kind == "wait").Minutes);
        Assert.Contains(v.Tile, x => x.Kind == "sleep");
        Assert.DoesNotContain(AllVerbs(v), x => x.Label == "Rest");
        Assert.Equal(["north", "east", "south", "west"], v.Walk.Select(w => w.Dir!));
        Assert.Equal(AllVerbs(v).Count(), AllVerbs(v).Select(x => x.Id).Distinct().Count());
        Assert.True(v.Place.Camp);
        Assert.Equal(["warmth", "food", "water", "rest", "company", "vitality"], v.Vitals.Select(x => x.Stat));
    }

    /// Company is a bar like the others, read off the body, and turns low and critical at its own Want and Need lines, which
    /// only it carries.
    [Fact]
    public void The_company_bar_reads_the_body_and_carries_its_want_and_need_lines()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        h.World.Agent(AgentId.Player).Body.CompanyPct = 0.4;
        var v = Parse(h.View());
        var company = Assert.Single(v.Vitals, x => x.Stat == "company");
        Assert.Equal(0.4, company.Pct, 3);
        Assert.Equal((Priorities.CompanyWantPct, Priorities.CompanyNeedPct), (company.WantPct, company.NeedPct));
        Assert.All(v.Vitals.Where(x => x.Stat is not ("company" or "rest")), x => Assert.Null(x.WantPct));
    }

    /// The rest bar falls along the Sim's own tiredness lines, not straight to the full hour, and carries its Want and Need lines
    /// so the page's colour turns where the Sim's does: amber past Want, red past Need.
    [Theory]
    [InlineData("0h", 1.0, "")]
    [InlineData("want", 0.5, "")]
    [InlineData("need", 0.35, "low")]
    [InlineData("24h", 0.2833, "crit")]
    [InlineData("36h", 0.15, "crit")]
    public void The_rest_bar_falls_along_the_sims_tiredness_lines(string awake, double shown, string level)
    {
        var human = SpeciesTable.Of(Species.Human);
        double debt = awake switch
        {
            "want" => SleepDebt.WakingDayMinutes(human),
            "need" => SleepDebt.OnsetMinutes(human),
            _ => double.Parse(awake.TrimEnd('h'), System.Globalization.CultureInfo.InvariantCulture) * 60,
        };
        var h = new GameHost();
        h.NewGame(Seed);
        h.World.Agent(AgentId.Player).Body.SleepDebtMinutes = debt;
        var v = Parse(h.View());
        var rest = Assert.Single(v.Vitals, x => x.Stat == "rest");
        Assert.Equal(shown, rest.Pct, 3);
        Assert.Equal(rest.Pct, v.Body.RestedPct);
        string Level(double pct) => pct < rest.NeedPct ? "crit" : pct < rest.WantPct ? "low" : "";
        Assert.Equal(level, Level(rest.Pct));
    }

    /// Loneliness costs nothing above the Want line, so the chip shows only once the drain alone takes company under it;
    /// the same hour beside someone fills it instead, and no chip shows.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Alone_under_the_want_line_shows_the_lonely_chip_and_with_company_none(bool withCompany, bool lonely)
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var player = h.World.Agent(AgentId.Player);
        foreach (var other in h.World.Agents.Values.Where(a => !a.Mind.FromInput && a.Species == Species.Human).Select(a => a.Id).ToList()) Agents.Remove(h.World, other);
        if (withCompany) Npc.Spawn(h.World, player.Tile);
        player.Body.CompanyPct = Priorities.CompanyWantPct + 0.01;
        Assert.DoesNotContain(Parse(h.View()).Alerts, a => a.Id == "lonely");

        Sim.Step(h.World, new Wait(AgentId.Player), 60);

        Assert.Equal(lonely, player.Body.CompanyPct < Priorities.CompanyWantPct);
        var chips = Parse(h.View()).Alerts.Where(a => a.Id == "lonely");
        if (!lonely) Assert.Empty(chips);
        else
        {
            var chip = Assert.Single(chips);
            Assert.Equal("Lonely", chip.Text);
            Assert.Equal("Sleep is less restful", chip.Lines[^1]);
        }
    }

    /// The food bar's tooltip shows the muscle beside the fat, and an impaired chip names what holds it down, each
    /// cause with the share it leaves.
    [Fact]
    public void The_food_tip_shows_muscle_and_an_impaired_chip_names_its_cause()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        var body = h.World.Agent(AgentId.Player).Body;
        Assert.Contains($"Muscle {body.MuscleKg:0.0} kg", v.Vitals.Single(x => x.Stat == "food").Details);
        Assert.DoesNotContain(v.Alerts, a => a.Id == "impaired-moving");

        // Thirst alone: the share it leaves is all of the loss.
        body.HydrationMl = 0;
        var chip = Assert.Single(Parse(h.View()).Alerts, a => a.Id == "impaired-moving");
        Assert.Equal(chip.Lines[0].Replace("Moving", "Thirst", StringComparison.Ordinal), Assert.Single(chip.Lines.Skip(1)));

        body.BloodPct = 0.85;
        chip = Assert.Single(Parse(h.View()).Alerts, a => a.Id == "impaired-moving");
        Assert.Equal(["Blood loss", "Thirst"], chip.Lines.Skip(1).Select(l => l[..l.LastIndexOf(' ')]));
    }

    /// A verb with a choice lists its variants; the chosen one is what runs, and an index it lacks is refused.
    [Fact]
    public void A_variant_is_chosen_by_index_and_runs_as_chosen()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        var put = v.PackVerbs.First(x => x.Label.StartsWith("Put down") && x.Variants is { Count: > 1 });
        var stack = v.Pack.Stacks.Single(s => s.Resource == put.Resource);
        Assert.Throws<ArgumentException>(() => h.Act($$"""{"verb":"{{put.Id}}","choice":99}"""));
        var after = Parse(h.Act($$"""{"verb":"{{put.Id}}","choice":0}"""));
        for (int i = 0; after.Underway is { Finished: false } && i < 50; i++) after = Parse(h.Act("""{"advance":5}"""));
        var left = after.Pack.Stacks.SingleOrDefault(s => s.Resource == stack.Resource);
        Assert.NotNull(left);
        Assert.True(left.Kg < stack.Kg);
        Assert.NotEmpty(left.Facts);
    }

    [Fact]
    public void An_id_from_an_older_view_is_refused_not_guessed()
    {
        var h = new GameHost();
        var first = Parse(h.NewGame(Seed));
        h.View(); // a new view: the old ids are gone
        var wait = Find(first, x => x.Kind == "wait", "wait");
        Assert.Throws<ArgumentException>(() => Act(h, wait.Id));
    }

    [Fact]
    public void A_refused_verb_finishes_at_once_with_its_reason_and_no_time_passes()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        var refused = AllVerbs(v).First(x => x.Refused != null);
        var after = Parse(Act(h, refused.Id));
        Assert.True(after.Underway!.Finished);
        Assert.Equal(("refused", refused.Refused), (after.Underway.Outcome, after.Underway.Reason));
        Assert.Equal(v.Minute, after.Minute);
    }

    [Fact]
    public void Every_trip_preview_sums_to_its_total_and_the_walk_takes_that_long()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        foreach (var w in v.Walk.Where(w => w.Trip != null))
            Assert.Equal(w.Trip!.TotalMinutes, w.Trip.Terms.Sum(t => t.Minutes));
        var go = v.Walk.First(w => w.Refused == null);
        var after = Run(h, go, chunk: 3);
        Assert.Equal(go.Trip!.TotalMinutes, after.Underway!.DoneMinutes);
        Assert.Equal(("finished", Traversal.Arrived.Words), (after.Underway.Outcome, after.Underway.Reason)); // an arrival is not an interruption
        Assert.Equal(v.Minute + go.Trip.TotalMinutes, after.Minute);
        Assert.False(after.Place.Camp);
    }

    [Fact]
    public void Every_odds_sheet_adds_up_to_its_total()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "supplied"));
        var sheets = AllVerbs(v).Select(x => x.Odds).Concat(AllVerbs(v).SelectMany(x => x.Make?.Outcomes.Select(o => o.Odds) ?? [])).OfType<OddsDto>().ToList();
        Assert.NotEmpty(sheets);
        Assert.Contains(AllVerbs(v), x => x.Kind == "fire" && x.Odds != null);
        foreach (var o in sheets)
        {
            Assert.Equal(o.RawPct, o.BasePct + o.Terms.Sum(t => t.DeltaPct), 9);
            Assert.Equal(Math.Clamp(o.RawPct, 0, 1), o.TotalPct, 9);
        }
    }

    /// An Eat verb says what its portion weighs and gives; Drink says where the water comes from, and a sleep offers its lengths.
    [Fact]
    public void Eat_and_drink_say_what_they_give_and_sleep_offers_its_lengths()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var pack = Items.Pack(h.World, AgentId.Player);
        Items.AddKg(pack, Resource.Berries, 0.5);
        Items.AddKg(pack, Resource.Water, 1.5);
        var v = Parse(h.View());
        Assert.Equal(["0.5 kg", "250 kcal", "+100 ml water"], v.PackVerbs.Single(x => x.Kind == "eat").Does);
        Assert.Equal(["from your waterskin, 1.5 L left"], v.Tile.Single(x => x.Kind == "drink").Does);
        Assert.Equal("1.5 of 4 L water", v.Pack.Gear.Single(g => g.Kind == "waterskin").Holds); // apart from the pack: not in its kilos
        Assert.Equal(Math.Round(Items.WeightKg(pack) - 1.5, 2), v.Pack.PackKg, 2);
        var sleep = v.Tile.Single(x => x.Kind == "sleep");
        Assert.Equal(Verbs.SleepDurations, sleep.Durations);
        Assert.Equal(60, Parse(h.Act($$"""{"verb":"{{sleep.Id}}","minutes":60}""")).Underway!.TotalMinutes);
    }

    /// Each sleep length forecasts the core after it, as Sim.CoreAfterF does for a sleep on the tile: on a winter
    /// night with no fire a full night's sleep cools the core; by a large fire it does not.
    [Fact]
    public void Each_sleep_length_forecasts_the_core_after_it()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var me = w.Agent(AgentId.Player);
        w.Minute = 198 * 1440 + 13 * 60; // 15 January, 22:00
        foreach (var f in w.Fires.Values.Where(f => f.Tile == me.Tile)) f.BurningKg.Clear();

        var cold = Parse(h.View());
        var sleep = cold.Tile.Single(x => x.Kind == "sleep");
        Assert.Equal(sleep.Durations!.Count, sleep.CoreAfterDurationsF!.Count);
        for (int i = 0; i < sleep.Durations.Count; i++)
            Assert.Equal(Math.Round(Sim.CoreAfterF(w, AgentId.Player, [(Activities.HoldOf<Sleep>(), me.Tile, sleep.Durations[i])]), 1),
                sleep.CoreAfterDurationsF[i]);
        Assert.True(Night(cold) < cold.Body.CoreTempF - 0.5, $"no fire: {Night(cold)} from {cold.Body.CoreTempF}");

        if (Fire.PitAt(w, me.Tile) == null)
            w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = me.Tile };
        w.Fires[Fire.PitAt(w, me.Tile)!.Value].BurningKg[Resource.BirchFirewood] = 5;
        var warm = Parse(h.View());
        Assert.True(Night(warm) >= warm.Body.CoreTempF, $"by a fire: {Night(warm)} from {warm.Body.CoreTempF}");

        static double Night(ViewDto v)
        {
            var s = v.Tile.Single(x => x.Kind == "sleep");
            return s.CoreAfterDurationsF![s.Durations!.ToList().IndexOf(Verbs.SleepMinutes)];
        }
    }

    /// A dressing is offered for each bleeding cut with what it would do, and the body screen shows the cut dressed.
    [Fact]
    public void A_bleeding_player_is_offered_dressings_and_sees_the_wound_dressed()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "bleeding"));
        var dressings = v.PackVerbs.Where(x => x.Kind == "remedy").ToList();
        Assert.Equal(4, dressings.Count); // two remedies, two cuts each
        Assert.All(dressings, x => Assert.Equal((5, true), (x.Minutes, x.Does?.Single().StartsWith("bleeding ", StringComparison.Ordinal))));
        var bandage = dressings.First(x => x.Label.StartsWith("Put a moss bandage", StringComparison.Ordinal));
        Assert.EndsWith(", dressed for 24 h", bandage.Does!.Single());
        var after = Run(h, bandage);
        Assert.Contains(after.Body.Injuries, i => i.Text.Contains(", dressed with a moss bandage, ", StringComparison.Ordinal));
    }

    /// A fall on the way lands an injury the body screen names with its cause and minute, and the log tells it whole.
    [Fact]
    public void A_falls_injury_reaches_the_body_screen_with_its_cause()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "fall"));
        Assert.Empty(v.Body.Injuries);
        var after = Run(h, v.Walk.Single(w => w.Dir == "east"));
        output.WriteLine(string.Join("\n", after.Body.Injuries.Select(i => $"{i.Text} | {i.Cause} | {i.Dealt}").Concat(after.Log.Select(l => l.Text))));
        var hurt = Assert.Single(after.Body.Injuries);
        Assert.NotNull(hurt.Cause);
        Assert.InRange(hurt.Dealt!.Value, v.Minute, after.Minute);
        Assert.Contains(after.Log, l => l.Text.EndsWith($", from {hurt.Cause}.", StringComparison.Ordinal));
    }

    /// Bare hands and feet in deep cold: the body screen names the frostbite by fingers and toes.
    [Fact]
    public void A_frostbitten_player_sees_frostbitten_fingers_or_toes()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "frostbite"));
        Assert.Contains(v.Body.Injuries, i => i.Text.StartsWith("frostbitten fingers on the left hand", StringComparison.Ordinal));
        Assert.Contains(v.Body.Injuries, i => i.Text.StartsWith("frostbitten toes on the right foot", StringComparison.Ordinal));
    }

    /// The frostbite carries the minute it broke the skin and its kind, so the page flashes the cold for it.
    [Fact]
    public void The_frostbite_scenarios_view_carries_the_minute_it_was_dealt()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "frostbite"));
        var bites = v.Body.Injuries.Where(i => i.Text.Contains("frostbitten", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(bites);
        Assert.All(bites, i => Assert.Equal("frostbite", i.Kind));
        Assert.All(bites, i => Assert.InRange(i.Dealt!.Value, 0, v.Minute));
    }

    /// An injury says how bad it is, so the page lands a graze lightly and a spear through the chest as hard as it can: a
    /// light cut under a deep one, a deep one under a puncture to the lung.
    [Fact]
    public void An_injury_carries_how_bad_it_is_deeper_and_bleeding_worse()
    {
        double SeverityAfter(double amount, DamageType type, BodyTarget target)
        {
            var h = new GameHost(); h.NewGame(Seed);
            Body.Damage(h.World.Agent(AgentId.Player).Body, new DamageInfo(amount, type, target), Rng.ForSystem(1, "severity"));
            return Assert.Single(Parse(h.View()).Body.Injuries).Severity;
        }
        double light = SeverityAfter(0.1, DamageType.Sharp, BodyTarget.LeftArm), bite = SeverityAfter(0.75, DamageType.Sharp, BodyTarget.LeftLeg),
            spear = SeverityAfter(2.0, DamageType.Pierce, BodyTarget.Chest);
        output.WriteLine($"light {light}, bite {bite}, spear {spear}");
        Assert.InRange(light, 0.01, 0.1);
        Assert.True(bite > light && spear > bite);
        Assert.Equal(1, spear);
    }

    /// The page's body-feel.js feels the body from the view's own effects: the cold scenario shivers and is hypothermic, the
    /// spent one is tired past half.
    [Fact]
    public void The_cold_and_spent_scenarios_carry_the_effects_the_map_is_drawn_from()
    {
        var cold = new GameHost(); cold.NewGame(Seed);
        var c = Parse(Scenarios.Apply(cold, "cold"));
        Assert.InRange(c.Body.CoreTempF, 92, 95);
        Assert.Contains(c.Body.Effects, e => e.Name == "Shivering" && e.Severity > 0.5);
        Assert.Contains(c.Body.Effects, e => e.Name == "Hypothermic" && e.Severity > 0);
        var spent = new GameHost(); spent.NewGame(Seed);
        var s = Parse(Scenarios.Apply(spent, "spent"));
        Assert.Contains(s.Body.Effects, e => e.Name == "Tired" && e.Severity > 0.5);
    }

    /// The deprived scenario is hungry and thirsty near full with nothing else wrong, for the shot that shows the map in colour.
    [Fact]
    public void The_deprived_scenario_is_hungry_and_thirsty_and_nothing_else()
    {
        var h = new GameHost(); h.NewGame(Seed);
        var d = Parse(Scenarios.Apply(h, "deprived"));
        Assert.Equal(["Hungry", "Thirsty"], d.Body.Effects.Select(e => e.Name).Order());
        Assert.All(d.Body.Effects, e => Assert.True(e.Severity > 0.95, $"{e.Name} {e.Severity}"));
    }

    /// A cleanser is offered for the festering cut with what it would do, and the body screen shows its infection.
    [Fact]
    public void A_festering_player_is_offered_cleansers_and_sees_the_infection()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var p = h.World.Agent(AgentId.Player);
        Body.Damage(p.Body, new DamageInfo(1.0, DamageType.Sharp, BodyTarget.LeftArm), Rng.ForSystem(1, "festering"));
        var arm = p.Body.Regions.Single(r => r.Name == "Left Arm");
        arm.Dress(arm.Injuries[^1], 0, null, infectionLevel: 0.62);
        var pack = Items.Pack(h.World, AgentId.Player);
        Items.AddPiece(pack, Resource.UsneaPoultice, 0.3);
        Items.AddKg(pack, Resource.Usnea, 0.02);
        var v = Parse(h.View());
        output.WriteLine(string.Join("\n", v.Body.Injuries.Select(i => i.Text).Concat(v.PackVerbs.Where(x => x.Kind == "remedy").Select(x => $"{x.Label} [{x.Does!.Single()}, {x.Minutes} min]"))));
        Assert.Contains(v.Body.Injuries, i => i.Text.Contains(", festering 62%", StringComparison.Ordinal));
        var cleansers = v.PackVerbs.Where(x => x.Kind == "remedy").ToList();
        Assert.Equal(2, cleansers.Count); // the poultice and the raw usnea, one cut
        var poultice = Assert.Single(cleansers, x => x.Label.StartsWith("Put an usnea poultice", StringComparison.Ordinal));
        Assert.Equal(["infection 62% to 22%, dressed for 12 h"], poultice.Does);
        var after = Run(h, poultice);
        Assert.Contains(after.Body.Injuries, i => i.Text.Contains(", infected 2", StringComparison.Ordinal));
    }

    /// Each effect carries what it does now, scaled by its severity, for the Effects panel's tooltip, as the old panel's rows did, #1054.
    [Fact]
    public void An_effect_carries_what_it_does_now_for_its_tooltip()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var body = h.World.Agent(AgentId.Player).Body;
        Effects.Set(body, EffectKind.Shivering, 0.5);
        Effects.Set(body, EffectKind.Fever, 0.5);
        var v = Parse(h.View());
        Assert.Equal(["Manipulation −10%", "Body heat +100%"], v.Body.Effects.Single(e => e.Name == "Shivering").Lines);
        Assert.Equal(["Consciousness −10%", "Core +1.0°F an hour", "Water −20 ml an hour"], v.Body.Effects.Single(e => e.Name == "Feverish").Lines);
    }

    /// Wet below the level that tells the alert over is left out of the effects list, so the list never reads Wet after "You are no longer wet", #1092.
    [Fact]
    public void Wet_below_the_level_told_over_is_left_out_of_the_effects_list()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var body = h.World.Agent(AgentId.Player).Body;
        Effects.Set(body, EffectKind.Wet, Body.WetOver - 0.001);
        Assert.DoesNotContain(Parse(h.View()).Body.Effects, e => e.Name == "Wet");
        Effects.Set(body, EffectKind.Wet, Body.WetOver);
        Assert.Contains(Parse(h.View()).Body.Effects, e => e.Name == "Wet");
    }

    /// The scenarios the panels' shots load: a fire with minutes of flame left, and two cuts a severity class apart, #1054.
    [Fact]
    public void The_lowfire_and_wounds_scenarios_hold_what_their_shots_show()
    {
        var low = new GameHost();
        low.NewGame(Seed);
        var fire = Parse(Scenarios.Apply(low, "lowfire")).Fire!;
        Assert.True(fire.Burning);
        Assert.InRange(fire.FuelHours * 60, 1, 9.9);
        var hurt = new GameHost();
        hurt.NewGame(Seed);
        var injuries = Parse(Scenarios.Apply(hurt, "wounds")).Body.Injuries.Select(i => i.Severity).Order().ToList();
        Assert.Equal(2, injuries.Count);
        Assert.InRange(injuries[0], 0, 0.29);
        Assert.InRange(injuries[1], 0.5, 0.79);
    }

    /// The vitals' lines leave out the bare percentage: the page opens each tooltip on it, coloured by its level, #1054.
    [Fact]
    public void The_vitals_lines_leave_the_percentage_to_the_page()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(h.View());
        Assert.All(v.Vitals, x => Assert.DoesNotContain(x.Details, d => d.EndsWith('%') && double.TryParse(d.TrimEnd('%'), out _)));
    }

    /// Spoiled meat reads so in the pack; too sick, eating is refused; juniper is offered with what it would do.
    [Fact]
    public void A_nauseous_player_sees_meat_going_off_cannot_eat_and_is_offered_juniper()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "nauseous"));
        Assert.Contains(v.Pack.Stacks, s => s.Amount == "2 cuts of raw meat, 5–60% spoiled");
        Assert.Contains(v.Body.Effects, e => e.Name == "Nauseous");
        Assert.Contains(v.PackVerbs, x => x.Kind == "eat" && x.Refused == "too sick to eat");
        var juniper = Assert.Single(v.PackVerbs, x => x.Kind == "remedy");
        Assert.Equal((1, "nauseous 70% to 40%"), (juniper.Minutes, juniper.Does!.Single()));
    }

    /// In pain and feverish: each tea and the willow bark are offered with what they would do, and drinking one eases.
    [Fact]
    public void A_player_in_pain_with_a_fever_is_offered_teas_and_willow_bark_and_drinking_one_eases()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "teas"));
        var remedies = v.PackVerbs.Where(x => x.Kind == "remedy").ToList();
        Assert.Equal(3, remedies.Count);
        Assert.All(remedies, r => Assert.Equal(1, r.Minutes));
        var willow = Assert.Single(remedies, r => r.Label.StartsWith("Drink a cup of willow bark tea"));
        Assert.Equal(["eased for 6 h, 0.3 L of water"], willow.Does);
        Assert.Contains(remedies, r => r.Label.StartsWith("Drink a cup of chaga tea") && r.Does!.Single().StartsWith("feverish 50% to 20%, nourished for 6 h"));
        Assert.Contains(remedies, r => r.Label == "Chew a strip of willow bark" && r.Does!.Single() == "eased for 3 h at 50%");
        var after = Run(h, willow);
        Assert.Contains(after.Body.Effects, e => e.Name == "Eased");
    }

    /// Coughing: the pine needle tea and the chewed needles are offered with what they would do, and the tea soothes.
    [Fact]
    public void A_coughing_player_is_offered_pine_needles_and_their_tea_and_drinking_it_soothes()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "cough"));
        var remedies = v.PackVerbs.Where(x => x.Kind == "remedy").ToList();
        Assert.Equal(2, remedies.Count);
        var tea = Assert.Single(remedies, r => r.Label.StartsWith("Drink a cup of pine needle tea"));
        Assert.StartsWith("soothed for 12 h, nourished for 6 h", tea.Does!.Single());
        Assert.Contains(remedies, r => r.Label == "Chew a handful of pine needles" && r.Does!.Single() == "soothed for 6 h");
        var after = Run(h, tea);
        Assert.Contains(after.Body.Effects, e => e.Name == "Soothed");
    }

    /// Chunking is the page's pacing, not the game's: waiting an hour in six steps leaves the world
    /// exactly as one step of an hour does.
    [Fact]
    public void A_wait_run_in_chunks_leaves_the_same_world_as_one_step()
    {
        var chunked = new GameHost();
        var wait = Find(Parse(chunked.NewGame(Seed)), x => x.Kind == "wait", "wait");
        Run(chunked, wait, chunk: 7);

        var whole = new GameHost();
        whole.NewGame(Seed);
        Sim.Step(whole.World, new Wait(AgentId.Player), wait.Minutes!.Value);

        Assert.Equal(Encoding.UTF8.GetString(whole.Save()), Encoding.UTF8.GetString(chunked.Save()));
    }

    [Fact]
    public void A_crossing_run_in_chunks_leaves_the_same_world_as_one_step()
    {
        var chunked = new GameHost();
        var v = Parse(chunked.NewGame(Seed));
        var go = v.Walk.First(w => w.Refused == null);
        Run(chunked, go, chunk: 2);

        var whole = new GameHost();
        whole.NewGame(Seed);
        Sim.Step(whole.World, new Travel(AgentId.Player, Enum.Parse<Direction>(go.Dir!, ignoreCase: true)), Verbs.UntilDoneMinutes);

        Assert.Equal(Encoding.UTF8.GetString(whole.Save()), Encoding.UTF8.GetString(chunked.Save()));
    }

    /// The pack shows a discrete resource by its count and a continuous one by its amount.
    [Fact]
    public void The_pack_counts_stones_and_tinder_and_weighs_tallow()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var pack = Items.Pack(h.World, AgentId.Player);
        Items.AddPieces(pack, Resource.Stone, [0.2, 0.3, 0.4]);
        Items.AddKg(pack, Resource.Tallow, 0.12);
        int tinder = Items.Count(pack, Resource.Tinder) + 2;
        Items.AddPieces(pack, Resource.Tinder, [0.05, 0.05]);
        var shown = Parse(h.View()).Pack.Stacks;
        Assert.Equal("3 stones", shown.Single(s => s.Resource == "Stone").Amount);
        Assert.Equal("120 g tallow", shown.Single(s => s.Resource == "Tallow").Amount);
        Assert.Equal($"{tinder} handfuls of tinder", shown.Single(s => s.Resource == "Tinder").Amount); // with the starting tinder
    }

    [Fact]
    public void Making_a_staff_runs_in_chunks_to_the_end_and_puts_one_staff_in_the_pack()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "supplied"));
        var staff = Find(v, x => x.Make?.Recipe == "staff", "make staff");
        Assert.Null(staff.Refused);
        Assert.Equal(1, staff.Make!.PlainPct + staff.Make.Outcomes.Sum(o => o.Odds.TotalPct), 9);
        var after = Run(h, staff, chunk: 1);
        Assert.True(after.Underway!.DoneMinutes > 1, "it ran in more than one chunk");
        Assert.Empty(after.Pack.Projects);
        // It either made the staff or failed: never a second project.
        bool made = after.Pack.Gear.Count(g => g.Kind == "staff") == 1;
        Assert.True(made || after.Log.Any(l => l.Text.Contains("failed")), "the staff was neither made nor failed");
    }

    /// The Phase 5 gate: the map is drawn from memory. Light a fire, step off camp, sleep while it dies:
    /// a sleeper sees nothing, so right after the sleep the map still shows it burning, though the truth is cold.
    [Fact]
    public void The_map_shows_the_camp_fire_as_last_seen_not_as_it_is()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "supplied"));
        for (int tries = 0; v.Fire is not { Burning: true }; tries++)
        {
            Assert.True(tries < 40, "the fire never caught");
            var light = Find(v, x => x.Kind == "fire" && x.Refused == null, "light a fire");
            v = Run(h, light);
            if (v.Fire is not { Burning: true }) v = Run(h, Find(v, x => x.Kind == "wait", "wait")); // let the hands warm
        }
        var camp = (v.Place.X, v.Place.Y);
        v = Run(h, v.Walk.First(w => w.Refused == null));
        Assert.Contains(v.Map.Places, p => (p.X, p.Y) == camp && p.Fire is not (null or "Cold" or "Embers"));

        v = Run(h, Find(v, x => x.Kind == "sleep", "sleep"), chunk: 60);
        var pit = h.World.Fires.Values.Single(f => f.CarriedBy == null && (f.Tile.X, f.Tile.Y) == camp);
        Assert.False(Fire.Burns(Fire.Phase(pit)), "the fire should have died in the night");
        var remembered = v.Map.Places.Single(p => (p.X, p.Y) == camp);
        Assert.True(remembered.Fire is not (null or "Cold" or "Embers"), $"the map shows {remembered.Fire}: it read the truth");

        v = Run(h, Find(v, x => x.Kind == "wait", "wait"));
        Assert.Contains(v.Map.Places, p => (p.X, p.Y) == camp && p.Fire is null or "Cold" or "Embers");
    }

    /// Each kind of remains and built thing reaches the map as its own mark, from memory: bones apart from a
    /// carcass with meat, a body, a rack, a cache apart from a pile, and a hidden stock the player discovered. A
    /// tile with nothing remembered but a discovery is still on the map.
    [Fact]
    public void The_map_marks_bones_a_body_a_rack_a_cache_and_a_discovery_from_memory()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var memory = Memory.Of(w.Agent(AgentId.Player));
        var camp = Map.Of(w).Camp;
        TileId Off(int dx) => new(camp.X + dx, camp.Y);
        memory.Places[Off(1)] = new TileMemory { SeenMinute = w.Minute, Carcasses = [new SeenCarcass(1, "Caribou", w.Minute, Bones: true)], Bodies = [new SeenBody(w.Minute)] };
        memory.Places[Off(2)] = new TileMemory { SeenMinute = w.Minute, Carcasses = [new SeenCarcass(2, "Caribou", w.Minute)], Rack = true, Cache = true };
        var found = Enumerable.Range(1, 40).SelectMany(r => Enumerable.Range(-r, 2 * r + 1)
                .SelectMany(dx => new[] { new TileId(camp.X + dx, camp.Y + r - Math.Abs(dx)), new TileId(camp.X + dx, camp.Y - r + Math.Abs(dx)) }))
            .Where(t => Map.Of(w).InBounds(t) && !memory.Places.ContainsKey(t))
            .SelectMany(t => Pools.At(w, t).Select((def, i) => new PoolId(t, i)))
            .First(id => Pools.Def(w, id) is StockPool { RevealAtHours: > 0 });
        memory.Discovered.Add(found);
        memory.Places[found.Tile] = new TileMemory { SeenMinute = w.Minute, SearchedHours = 1 }; // as Pools.Search leaves it

        var places = MapView.Remembered(w, w.Agent(AgentId.Player)).Places;
        var bones = places.Single(p => (p.X, p.Y) == (Off(1).X, Off(1).Y));
        Assert.True(bones is { Bones: true, Carcass: false, Body: true, Rack: false, Cache: false, Pile: false, Discovery: false }, $"{bones}");
        var built = places.Single(p => (p.X, p.Y) == (Off(2).X, Off(2).Y));
        Assert.True(built is { Bones: false, Carcass: true, Body: false, Rack: true, Cache: true, Pile: false, Discovery: false }, $"{built}");
        Assert.Contains(places, p => (p.X, p.Y) == (found.Tile.X, found.Tile.Y) && p.Discovery);
    }

    /// A grave reaches the map as its own mark: one dug beside camp, seen, and one held only in memory, far out of sight.
    [Fact]
    public void The_map_marks_a_grave_seen_and_a_grave_remembered()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var player = w.Agent(AgentId.Player);
        var m = Map.Of(w);
        var near = Enumerable.Range(1, 3).Select(dx => new TileId(player.Tile.X + dx, player.Tile.Y))
            .First(t => m.InBounds(t) && m.TerrainAt(t).IsPassable());
        w.Graves[new AgentId(900)] = new Grave(near, w.Minute, new Cause(AgentId.Player, "dug by you"));
        var far = new TileId(player.Tile.X < m.Width / 2 ? m.Width - 1 : 0, player.Tile.Y);
        var memory = Memory.Of(player);
        memory.Places[far] = new TileMemory { SeenMinute = w.Minute, Signs = [SeenSign.Of(Signs.GraveOf(new AgentId(901), new Grave(far, w.Minute, new Cause(AgentId.Player, "dug by you"))))] };

        Sim.Step(w, new Wait(AgentId.Player), 1);

        var places = MapView.Remembered(w, player).Places;
        Assert.Contains(places, p => (p.X, p.Y) == (near.X, near.Y) && p.Grave);
        var remembered = places.Single(p => (p.X, p.Y) == (far.X, far.Y));
        Assert.True(remembered is { Grave: true, Body: false, Bones: false }, $"{remembered}");
    }

    /// The remains scenario, played: each mark the player stood beside is on the map, and the far bones, out
    /// of sight, stay as seen when the world takes them away.
    [Fact]
    public void The_remains_scenario_puts_every_mark_on_the_map_as_last_seen()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "remains"));
        var places = v.Map.Places;
        Assert.Contains(places, p => p is { Fire: "Cold", Rack: true });
        Assert.Contains(places, p => p is { Carcass: true, Bones: true });
        Assert.Contains(places, p => p.Body);
        Assert.Contains(places, p => p.Grave);
        Assert.Contains(places, p => p is { Cache: true, Pile: true });
        Assert.Contains(places, p => p.Discovery);
        var visible = v.Map.Visible.ToHashSet();
        var far = places.Single(p => p.Bones && !p.Carcass && !visible.Contains(p.Y * v.Map.Width + p.X));
        var tile = new TileId(far.X, far.Y);
        h.World.Tiles[tile].Carcasses!.Clear();
        v = Parse(h.View());
        Assert.Contains(v.Map.Places, p => (p.X, p.Y) == (far.X, far.Y) && p.Bones);
    }

    /// Waking beside a fire that died in the night, the map draws the fire you are looking at, not the
    /// one you fell asleep to: the map and the fire panel tell the same story, so leaving, you remember
    /// what you saw.
    [Fact]
    public void Waking_by_a_dead_fire_the_map_shows_it_as_the_fire_panel_does()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "supplied"));
        for (int tries = 0; v.Fire is not { Burning: true }; tries++)
        {
            Assert.True(tries < 40, "the fire never caught");
            v = Run(h, Find(v, x => x.Kind == "fire" && x.Refused == null, "light a fire"));
            if (v.Fire is not { Burning: true }) v = Run(h, Find(v, x => x.Kind == "wait", "wait"));
        }
        v = Run(h, Find(v, x => x.Kind == "sleep", "sleep"), chunk: 60);
        Assert.False(v.Fire!.Burning, "the fire should have died in the night");
        var here = v.Map.Places.Single(p => (p.X, p.Y) == (v.Place.X, v.Place.Y));
        Assert.Equal(v.Fire.Phase, here.Fire);
    }

    /// Asleep by the fire, the player hears it go out and is told it then: waking, it is not told again, nor
    /// is the fire's change. Whatever else the morning tells is titled "Morning", not a homecoming.
    [Fact]
    public void The_fire_heard_going_out_in_the_night_is_told_once()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        // Alone: a companion would feed or relight the fire, and its going out in the night is what this tells.
        foreach (var other in h.World.Agents.Values.Where(a => (!a.Mind.FromInput && a.Species == Species.Human)).Select(a => a.Id).ToList()) Agents.Remove(h.World, other);
        var v = Parse(Scenarios.Apply(h, "supplied"));
        for (int tries = 0; v.Fire is not { Burning: true }; tries++)
        {
            Assert.True(tries < 40, "the fire never caught");
            v = Run(h, Find(v, x => x.Kind == "fire" && x.Refused == null, "light a fire"));
            if (v.Fire is not { Burning: true }) v = Run(h, Find(v, x => x.Kind == "wait", "wait"));
        }
        h.World.Agent(AgentId.Player).Body.SleepDebtMinutes = 48 * 60; // a night long enough for the fire to die
        var receipts = new List<ReceiptDto>();
        var sleep = Parse(Act(h, Find(v, x => x.Kind == "sleep", "sleep").Id));
        for (int i = 0; sleep.Underway is { Finished: false } && i < 10_000; i++)
        {
            if (sleep.Receipt != null) receipts.Add(sleep.Receipt);
            sleep = Parse(h.Act("""{"advance":60}"""));
        }
        if (sleep.Receipt != null) receipts.Add(sleep.Receipt);
        Assert.True(sleep.Fire is not { Burning: true } && sleep.Log.Any(l => l.Text == "The fire goes out."), $"the fire should have gone out in the night: {sleep.Fire} {string.Join(" | ", sleep.Log.Select(l => l.Text))}");
        var after = Parse(Act(h, Find(sleep, x => x.Kind == "wait", "wait").Id));
        for (int i = 0; ; i++)
        {
            if (after.Receipt != null) receipts.Add(after.Receipt);
            if (after.Underway is not { Finished: false } || i > 100) break;
            after = Parse(h.Act("""{"advance":10}"""));
        }
        Assert.True(after.Log.Count < GameHost.MaxLog, "the log let go of lines: the count below would miss some");
        var told = after.Log.Concat(receipts.SelectMany(r => r.Lines)).Select(l => l.Text).ToList();
        Assert.Single(told, t => t == "The fire goes out.");
        Assert.DoesNotContain(told, t => t.StartsWith("The fire was", StringComparison.Ordinal));
        Assert.All(receipts, r => Assert.Equal("Morning", r.Title));
    }

    /// A lone player's sleep is one sleep, whether it runs out or is stopped: told once as it ends, however the page cuts it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_lone_sleep_is_told_once_as_it_ends(bool stopped)
    {
        var h = new GameHost();
        h.NewGame(new NewGameDto(CalmSeed, Camp: 0));
        var body = h.World.Agent(AgentId.Player).Body;
        (body.SleepDebtMinutes, body.CompanyPct) = (48 * 60, 0);
        int Told(ViewDto v) => v.Log.Count(l => l.Text == "You slept more lightly, being alone.");
        var view = Parse(h.View());
        view = Parse(Act(h, Find(view, x => x.Kind == "sleep", "sleep").Id));
        for (int chunk = 0; chunk < 3 || !stopped && view.Underway is { Finished: false }; chunk++)
        {
            Assert.Equal(0, Told(view));
            view = Parse(h.Act("""{"advance":10}"""));
        }
        if (stopped) view = Parse(h.Act("""{"stop":true}"""));
        Assert.True(view.Underway is { Finished: true });
        Assert.Equal(1, Told(view));
    }

    /// Company found while asleep: only the sleep's end says whether it was a lone one.
    [Fact]
    public void A_sleep_that_begins_alone_and_ends_in_company_is_not_told_as_a_lone_one()
    {
        var h = new GameHost();
        h.NewGame(new NewGameDto(CalmSeed, Camp: 0));
        var body = h.World.Agent(AgentId.Player).Body;
        (body.SleepDebtMinutes, body.CompanyPct) = (48 * 60, 0);
        Act(h, Find(Parse(h.View()), x => x.Kind == "sleep", "sleep").Id);
        h.Act("""{"advance":10}""");
        body.CompanyPct = 1;
        h.Act("""{"advance":10}""");
        var view = Parse(h.Act("""{"stop":true}"""));
        Assert.True(view.Underway is { Finished: true });
        Assert.DoesNotContain(view.Log, l => l.Text == "You slept more lightly, being alone.");
    }

    /// Back at camp after a trip, the page shows the camp as it is: no receipt of what happened or changed while away.
    [Fact]
    public void Coming_back_to_camp_after_a_trip_shows_no_receipt()
    {
        var h = new GameHost();
        var receipts = new List<ReceiptDto>();
        var v = Run(h, Find(Parse(h.NewGame(Seed)), x => x.Kind == "wait", "wait"), receipts: receipts); // the camp taken in before leaving
        var w = h.World;
        var camp = w.Agent(AgentId.Player).Tile;
        v = Run(h, Find(v, x => x.Kind == "walk" && x.Dir == "east", "walk east"), receipts: receipts);
        Assert.NotEqual(camp, w.Agent(AgentId.Player).Tile);
        Items.AddPiece(Items.PileAt(w, camp), Resource.Stone, 0.5); // something changed at camp while away
        v = Run(h, Find(v, x => x.Kind == "wait", "wait"), receipts: receipts);
        Run(h, Find(v, x => x.Kind == "walk" && x.Dir == "west", "walk west"), chunk: 1, receipts: receipts);
        Run(h, Find(Parse(h.View()), x => x.Kind == "wait", "wait"), chunk: 1, receipts: receipts);
        Assert.Equal(camp, w.Agent(AgentId.Player).Tile);
        Assert.True(Memory.Of(w.Agent(AgentId.Player)).Place(w, camp)!.Pile!.ContainsKey(Resource.Stone), "back at camp, the stone should be seen");
        Assert.Empty(receipts.Select(r => r.Title)); // the titles, so a failure says which receipt came
    }

    /// Waking still tells what changed where the player slept: the Morning receipt.
    [Fact]
    public void Waking_to_a_pile_changed_in_the_night_shows_the_morning_receipt()
    {
        var h = new GameHost();
        var receipts = new List<ReceiptDto>();
        var v = Run(h, Find(Parse(h.NewGame(Seed)), x => x.Kind == "wait", "wait"), receipts: receipts); // the camp taken in before sleeping
        var w = h.World;
        var camp = w.Agent(AgentId.Player).Tile;
        w.Agent(AgentId.Player).Body.SleepDebtMinutes = 12 * 60;
        var sleep = Find(v, x => x.Kind == "sleep", "sleep");
        Items.AddPiece(Items.PileAt(w, camp), Resource.Stone, 0.5); // put down after the player lay down
        v = Run(h, sleep, chunk: 60, receipts: receipts);
        Run(h, Find(v, x => x.Kind == "wait", "wait"), chunk: 1, receipts: receipts);
        var morning = Assert.Single(receipts);
        Assert.Equal("Morning", morning.Title);
        Assert.Contains(morning.Lines, l => l.Text.Contains("stone", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_map_sends_only_explored_tiles_and_the_tiles_in_sight_are_explored()
    {
        var v = Parse(new GameHost().NewGame(Seed));
        Assert.Equal(v.Map.Width * v.Map.Height, v.Map.Known.Length);
        int known = v.Map.Known.Count(c => c != MapView.UnknownCode);
        Assert.InRange(known, 10, v.Map.Known.Length / 4);
        Assert.All(v.Map.Visible, i => Assert.NotEqual(MapView.UnknownCode, v.Map.Known[i]));
    }

    [Theory]
    [InlineData(Seed)]
    [InlineData(17)]
    public void The_map_sends_exactly_the_ravines_and_cliffs_beside_known_tiles(int seed)
    {
        var v = Parse(new GameHost().NewGame(seed));
        var m = Survival.Map.Generate(seed);
        bool Known(int x, int y) => v.Map.Known[y * v.Map.Width + x] != MapView.UnknownCode;
        var expected = m.Edges
            .Where(e => e.Value is Survival.EdgeType.Ravine or Survival.EdgeType.Cliff
                && (Known(e.Key.Item1.X, e.Key.Item1.Y) || Known(e.Key.Item2.X, e.Key.Item2.Y)))
            .Select(e => (e.Key.Item1.X, e.Key.Item1.Y, e.Key.Item2.X, e.Key.Item2.Y, e.Value == Survival.EdgeType.Ravine ? "ravine" : "cliff"))
            .Order().ToList();
        var sent = v.Map.Edges.Select(e => (e.Ax, e.Ay, e.Bx, e.By, e.Kind)).Order().ToList();
        Assert.Equal(expected, sent);
        Assert.All(v.Map.Edges, e => Assert.Equal(1, Math.Abs(e.Ax - e.Bx) + Math.Abs(e.Ay - e.By)));
    }

    [Fact]
    public void Save_and_load_give_back_the_same_world_and_view()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        Run(h, v.Walk.First(w => w.Refused == null));
        var bytes = h.Save();
        var before = Parse(h.View());

        var loaded = new GameHost();
        var after = Parse(loaded.Load(bytes));
        Assert.Equal(Encoding.UTF8.GetString(bytes), Encoding.UTF8.GetString(loaded.Save()));
        Assert.Equal(before.Minute, after.Minute);
        Assert.Equal(before.Map.Known, after.Map.Known);
        Assert.Equal(before.Place, after.Place);
        Assert.Equal(AllVerbs(before).Select(x => (x.Label, x.Refused)), AllVerbs(after).Select(x => (x.Label, x.Refused)));
    }

    [Fact]
    public void A_fight_lists_the_grid_and_its_actions_and_a_round_takes_a_minute()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "fight"));
        Assert.NotNull(v.Combat);
        Assert.Contains(v.Combat!.Units, u => u.IsPlayer);
        Assert.Contains(v.Combat.Units, u => u.Team == 1);
        Assert.Contains(v.Combat.Actions, a => a.Label == "Wait" && a.Refused == null);
        Assert.All(v.Combat.Actions.Concat(v.Combat.Targets.Select(t => t.Turn)), a => Assert.NotNull(a.Icon)); // the page names no action
        Assert.Equal("ui/clock", v.Combat.Actions.First(a => a.Label == "Wait").Icon);
        Assert.All(v.Walk, w => Assert.Equal(Sim.InAnEncounter, w.Refused));
        var advance = v.Combat.Actions.First(a => a.Label == "Advance");
        var after = Run(h, advance);
        Assert.Equal(v.Minute + 1, after.Minute);
    }

    /// The fight's "just now" is the fight's own lines, never the walk that came before it; and the
    /// round that ends the fight says how it ended, where the page shows the end of what was under way.
    [Fact]
    public void A_fight_tells_its_own_rounds_and_its_last_round_says_how_it_ended()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        v = Run(h, v.Walk.First(w => w.Refused == null));
        Assert.DoesNotContain(v.Log, l => l.Text.StartsWith("You reach", StringComparison.Ordinal)); // a step onto ordinary ground is not told
        v = Parse(Scenarios.Apply(h, "fight"));
        Assert.Empty(v.Combat!.Lines);
        long from = v.Minute;
        var told = new List<LogDto>();
        for (int round = 0; v.Combat != null; round++)
        {
            Assert.True(round < 200, "the fight never ended");
            Assert.All(v.Combat.Lines, l => Assert.True(l.Minute > from, $"'{l.Text}' is from before the fight"));
            told.AddRange(v.Combat.Lines.Where(l => !told.Contains(l)));
            var acts = v.Combat.Actions;
            var act = acts.FirstOrDefault(a => a.Label == "Attack" && a.Refused == null)
                ?? acts.FirstOrDefault(a => a.Label == "Advance" && a.Refused == null) ?? acts.First(a => a.Label == "Wait");
            v = Run(h, act);
        }
        Assert.NotEmpty(told); // blows were struck, one way or the other
        Assert.All(told, l => Assert.DoesNotMatch("Someone|pack", l.Text)); // each blow names the one it hurt
        Assert.StartsWith("The fight is over", v.Underway!.Reason);
    }

    /// A herd standing where the player is can be hunted from the page: its verb is a hunt, and
    /// taking it puts the player on the grid with it.
    [Fact]
    public void A_herd_on_the_tile_offers_a_hunt_that_opens_a_fight()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        Agents.SpawnGroup(h.World, Species.Caribou, h.World.Agent(AgentId.Player).Tile, 3);
        var hunt = Find(Parse(h.View()), x => x.Kind == "hunt" && x.Refused == null, "hunt");
        var v = Run(h, hunt);
        Assert.NotNull(v.Combat);
        Assert.Contains(v.Combat!.Units, u => u.Team == 1);
    }

    /// Out on your feet, foraging until you drop asleep where you stand.
    static (GameHost Host, ViewDto View) Exhausted()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        h.World.Agent(AgentId.Player).Body.SleepDebtMinutes = 48 * 60;
        return (h, Parse(h.View()));
    }

    /// Dropped asleep from exhaustion, the player has nothing to choose until they wake: the sleep is
    /// what is under way, run in the page's chunks like any verb, and the page is never handed a view
    /// with nothing under way while every verb but waiting is refused. Awake again, the verbs are back.
    [Fact]
    public void Dropping_asleep_from_exhaustion_runs_the_sleep_out_and_gives_the_verbs_back()
    {
        var (h, v) = Exhausted();
        bool dropped = false;
        for (int tries = 0; !dropped; tries++)
        {
            Assert.True(tries < 30, "never dropped asleep at zero energy");
            v = Parse(Act(h, Find(v, x => x.Kind == "gather" && x.Refused == null, "forage").Id));
            for (int i = 0; v.Underway is { Finished: false } && i < 10_000; i++)
            {
                if (Body.IsAsleep(h.World.Agent(AgentId.Player).Body)) dropped = true;
                v = Parse(h.Act("""{"advance":10}"""));
            }
            dropped |= v.Log.Any(l => l.Text == "You are asleep.");
            Assert.True(v.Underway!.Finished);
            Assert.False(Body.IsAsleep(h.World.Agent(AgentId.Player).Body), "the page was handed a finished verb while the player sleeps on");
        }
        Assert.Contains(v.Log, l => l.Text == "You are no longer asleep.");
        Assert.Contains(AllVerbs(v), x => x.Kind == "gather" && x.Refused == null);
    }

    /// The page's idle clock: a wait act runs its minutes at once, and leaves nothing under way, so the next press,
    /// save or wait needs no stop first.
    [Fact]
    public void A_wait_act_runs_the_minutes_with_nothing_left_under_way()
    {
        var h = new GameHost();
        var before = Parse(h.NewGame(Seed));
        var v = Parse(h.Act("""{"wait":1}"""));
        Assert.Equal(before.Minute + 1, v.Minute);
        Assert.Equal(("wait", "finished"), (v.Underway!.Kind, v.Underway.Outcome));
        var twin = new GameHost();
        twin.NewGame(Seed);
        Act(twin, Find(Parse(twin.View()), x => x.Kind == "wait", "wait").Id);
        var waitedTwin = Parse(twin.Act("""{"advance":1}"""));
        Assert.Equal(waitedTwin.Log.Select(l => l.Text), v.Log.Select(l => l.Text)); // it says no more than a Wait's minute
        h.Save();
        v = Parse(Act(h, Find(v, x => x.Kind == "wait", "wait").Id));
        Assert.False(v.Underway!.Finished);
        Assert.Throws<InvalidOperationException>(() => h.Act("""{"wait":1}""")); // only with nothing under way
    }

    /// A predator coming on stops the idle clock's minute as it stops a Wait: the minute comes back interrupted, with why.
    [Fact]
    public void A_predator_coming_on_interrupts_a_wait_act()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "prowler"));
        for (int i = 0; i < 20 && v.Underway?.Outcome != "interrupted"; i++) v = Parse(h.Act("""{"wait":1}"""));
        Assert.Equal(("interrupted", "a predator in sight"), (v.Underway!.Outcome, v.Underway.Reason));
    }

    /// The body's own sleep is not the player's to stop: a stop while asleep leaves it under way.
    [Fact]
    public void A_stop_while_dropped_asleep_leaves_the_sleep_under_way()
    {
        var (h, v) = Exhausted();
        bool Asleep() => Body.IsAsleep(h.World.Agent(AgentId.Player).Body);
        for (int tries = 0; !Asleep(); tries++)
        {
            Assert.True(tries < 30, "never dropped asleep at zero energy");
            v = Parse(Act(h, Find(v, x => x.Kind == "gather" && x.Refused == null, "forage").Id));
            for (int i = 0; v.Underway is { Finished: false } && !Asleep() && i < 10_000; i++) v = Parse(h.Act("""{"advance":1}"""));
        }
        var stopped = Parse(h.Act("""{"stop":true}"""));
        Assert.True(Asleep());
        Assert.False(stopped.Underway!.Finished);
    }

    [Fact]
    public void Death_and_the_crossing_are_the_outcome()
    {
        var dead = new GameHost();
        dead.NewGame(Seed);
        var d = Parse(Scenarios.Apply(dead, "dead"));
        Assert.Equal("died", d.Outcome);
        Assert.NotNull(d.Death);

        var won = new GameHost();
        won.NewGame(Seed);
        var w = Parse(Scenarios.Apply(won, "won"));
        Assert.Equal("crossed", w.Outcome);
        Assert.All(w.Map.Surface, s => Assert.NotEqual('.', w.Map.Known[s.I])); // in sight from a tile never looked around: no ground for the unknown
    }

    /// A player who bleeds out from a wolf's bite reads the cause, the wolf, the wound and its bleeding, and
    /// how much blood was left.
    [Fact]
    public void A_wolf_bite_bled_out_reads_its_cause_the_wolf_the_wound_and_the_blood()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var death = Parse(Scenarios.Apply(h, "dead")).Death!;

        Assert.Equal("Blood loss", death.Cause);
        Assert.Equal("a wolf", death.By);
        Assert.Contains(death.Injuries, i => i.StartsWith("a deep cut on the left") && i.Contains(", bleeding"));
        Assert.Contains(death.Effects, e => e.Name == "Bleeding");
        var blood = Assert.Single(death.Needs, n => n.Label == "Blood");
        double bloodPct = h.World.Agent(AgentId.Player).Body.BloodPct;
        Assert.True(bloodPct <= 0.5, $"blood {bloodPct:P0}: not bled out");
        Assert.Equal($"{Math.Round(bloodPct * 100)}%", blood.Value);
    }

    /// A player dead of the cold reads the cause and their core temperature, and no need that was still well.
    [Fact]
    public void A_death_by_cold_reads_the_core_temperature_and_no_need_that_was_well()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var body = h.World.Agent(AgentId.Player).Body;
        var rng = h.World.Rng("test", AgentId.Player);
        var cold = new SurvivalContext { AirTempF = -40, WindLevel = 1, ClothingClo = 0, ActivityFactor = 1.0 };
        for (int i = 0; i < 48 * 60 && Body.IsAlive(body); i++) Body.Update(body, cold, rng);
        var death = Parse(h.View()).Death!;

        Assert.Equal("The cold", death.Cause);
        Assert.Null(death.By);
        var core = Assert.Single(death.Needs);
        Assert.Equal("Core temperature", core.Label);
        Assert.Equal($"{body.CoreTempF:0.0}°F", core.Value);
    }

    /// The death screen places the death in the run: the place's name, the day and the time it died.
    [Fact]
    public void A_death_gives_the_place_and_the_day_and_time()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "dead"));
        var died = h.World.Agent(AgentId.Player).Body.DiedMinute!.Value;

        Assert.Equal(v.Place.Name, v.Death!.Place);
        Assert.False(string.IsNullOrWhiteSpace(v.Death.Place));
        Assert.Equal(Weather.DayNumber(died), v.Death.Day);
        Assert.Equal(Weather.MinuteOfDay(died), v.Death.MinuteOfDay);
        Assert.True(died > 0, "died at the first minute: the scenario did not live through its bleeding");
    }

    /// The daylight countdown is the sky's light, which work goes by where no fire burns: while it shows light
    /// left, nothing is too dark to see by, and it runs out the minute work would be. The player is alone
    /// here, so nobody lights the camp.
    [Fact]
    public void The_daylight_countdown_runs_out_when_work_goes_dark()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        foreach (var other in h.World.Agents.Values.Where(a => (!a.Mind.FromInput && a.Species == Species.Human)).Select(a => a.Id).ToList()) Agents.Remove(h.World, other);
        var v = Parse(h.View());
        var p = h.World.Agent(AgentId.Player);
        for (int i = 0; i < 96; i++) // two days and nights, half an hour at a time
        {
            Assert.Empty(Fire.FlamesOn(h.World, p.Tile)); // this walk is by the sky's light alone
            bool dark = Work.TooDarkToWork(h.World, p);
            Assert.True(dark == (v.Clock.DaylightLeftMinutes == 0),
                $"at {v.Clock.MinuteOfDay / 60}:{v.Clock.MinuteOfDay % 60:00} the page shows {v.Clock.DaylightLeftMinutes} min of light, and work is {(dark ? "" : "not ")}too dark");
            Sim.Step(h.World, new Wait(AgentId.Player), 30);
            v = Parse(h.View());
        }
    }

    [Fact]
    public void A_calm_start_shows_no_alerts()
    {
        var v = Parse(new GameHost().NewGame(Seed));
        Assert.Empty(v.Alerts);
    }

    /// A full pack in the starting outfit is a full load, not an overload; past it, the page says so.
    [Fact]
    public void Overloaded_shows_past_a_full_load_and_not_at_a_full_pack()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var pack = Items.Pack(h.World, AgentId.Player);
        Items.AddKg(pack, Resource.Peat, Items.PackRoomKg(pack));
        var full = Parse(h.View());
        Assert.DoesNotContain(full.Alerts, a => a.Id == "overloaded");
        Assert.Equal(full.Pack.CapacityKg, full.Pack.PackKg, 2);
        Items.AddKg(pack, Resource.Peat, 1);
        Assert.Contains(Parse(h.View()).Alerts, a => a.Id == "overloaded");
    }

    /// The page reads these from the Sim: the journal is Sim's narration, the pack has its verbs,
    /// and the map carries the ground in sight.
    [Fact]
    public void The_journal_reads_in_words_the_pack_has_verbs_and_the_map_has_the_ground()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        Assert.Contains(v.PackVerbs, x => x.Kind == "takeoff");
        Assert.Contains(v.PackVerbs, x => x.Kind == "putdown");
        var go = v.Walk.First(w => w.Refused == null);
        var after = Run(h, go, chunk: 3);
        Assert.DoesNotContain(after.Log, l => l.Text.StartsWith("You reach ", StringComparison.Ordinal)); // a step onto ordinary ground is not told
        Assert.All(after.Log, l => Assert.DoesNotMatch("[a-z][A-Z]", l.Text));
        Assert.All(after.Map.Surface, s => Assert.NotEqual('.', after.Map.Known[s.I]));
        Assert.Equal(after.Map.Surface.OrderBy(s => s.I).Select(s => s.I), after.Map.Surface.Select(s => s.I));
    }

    // ---- the ground on the map: in sight as it is, out of sight as last seen ----

    /// Ground is kept per class, so a scene's ground is set on the tile's whole class.
    static void EditGround(World w, TileId t, Action<GroundState> edit)
    {
        var g = Ground.At(w, t);
        edit(g);
        Ground.SetClassState(w, t, g);
    }

    static void Snow(World w, TileId t, double depthM) =>
        EditGround(w, t, g => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = depthM, CompactionPct = 0.3, FrozenFractionPct = 1 }));

    static TileId InSightOfPlayer(World w)
    {
        var p = w.Agent(AgentId.Player);
        return Sight.InView(w, p).First(t => t != p.Tile && Map.Of(w).TerrainAt(t).IsPassable() && Map.Of(w).SiteAt(t) == null);
    }

    static int Index(World w, TileId t) => t.Y * Map.Of(w).Width + t.X;

    /// Bedding on the map: seen beside it, and kept as last seen once out of sight, after a save and load.
    [Fact]
    public void Bedding_shows_on_the_map_and_is_remembered_as_last_seen()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var camp = p.Tile;
        string? Bed(ViewDto v) => v.Map.Places.SingleOrDefault(q => (q.X, q.Y) == (camp.X, camp.Y))?.Bedding;
        Sim.Step(w, new Wait(AgentId.Player), 1);
        Assert.Equal("Sleeping area", Bed(Parse(h.View())));

        var m = Map.Of(w);
        p.Tile = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(f => m.TerrainAt(f).IsPassable() && m.SiteAt(f) == null && Math.Abs(f.X - camp.X) + Math.Abs(f.Y - camp.Y) > 2 * Sight.MaxTiles);
        p.Crossing = null;
        Sim.Step(w, new Wait(AgentId.Player), 1);
        Shelters.PlaceBedding(w, camp, BeddingKind.SleepingBag, new Cause(null, "test")); // replaced while nobody looked

        var loaded = new GameHost();
        var v = Parse(loaded.Load(h.Save()));
        Assert.DoesNotContain(Index(w, camp), v.Map.Visible);
        Assert.Equal("Sleeping area", Bed(v));
    }

    /// A bedding ground: a tile in sight that a herd has trodden shows as trodden on the map and in the signs,
    /// and once out of sight the person still remembers it as trodden, after a save and load.
    [Fact]
    public void A_trodden_tile_shows_on_the_map_and_in_signs_and_is_remembered_out_of_sight()
    {
        var h = new GameHost();
        h.NewGame(CalmSeed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var t = InSightOfPlayer(w);
        var herd = Agents.SpawnGroup(w, Species.Caribou, t, 20);
        foreach (var id in herd) w.Agent(id).Doing = new Doing { Plain = new Rest(id), MinutesLeft = 6 * 60 };
        for (long end = w.Minute + 6 * 60; w.Minute < end;) Sim.Step(w, new Wait(AgentId.Player), (int)(end - w.Minute));
        foreach (var id in herd) Agents.Remove(w, id);
        Sim.Step(w, new Wait(AgentId.Player), Memories.GlanceMinutes);
        var state = w.Tiles[t];

        Assert.True(Parse(h.View()).Map.Surface.Single(s => s.I == Index(w, t)).TroddenLevel >= Tracks.TroddenTileAt);
        Assert.Contains(Signs.At(w, t), s => s.Kind == SignKind.Trodden);
        Assert.Contains(Report.Finds(w), f => f.Tile == t && f.Kind == "trodden");

        var m = Map.Of(w);
        p.Tile = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(f => m.TerrainAt(f).IsPassable() && m.SiteAt(f) == null && Math.Abs(f.X - t.X) + Math.Abs(f.Y - t.Y) > 2 * Sight.MaxTiles);
        p.Crossing = null;
        Sim.Step(w, new Wait(AgentId.Player), 1);
        state.Trodden = null; // gone while nobody looked

        var loaded = new GameHost();
        var v = Parse(loaded.Load(h.Save()));
        Assert.DoesNotContain(Index(w, t), v.Map.Visible);
        Assert.Equal(0, Tracks.TroddenAt(loaded.World, t));
        Assert.True(v.Map.Surface.Single(s => s.I == Index(w, t)).TroddenLevel >= Tracks.TroddenTileAt);
    }

    /// Used ground is painted from the signs the player holds: a tile seen grazed is sent grazed, keeps it out of sight
    /// after the grazing has grown back and through a save and load, and loses it once seen again.
    [Fact]
    public void A_tile_seen_grazed_keeps_its_grazing_on_the_map_until_seen_again()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var home = p.Tile;
        var t = Map.Of(w).Camp;
        var forage = Pools.At(w, t).Select((def, i) => (def, i)).First(x => x.def is ForagePool);
        var id = new PoolId(t, forage.i);
        foreach (var item in ((ForagePool)forage.def).Items) Pools.SetGrazed(w, id, item.Resource, 0.8);
        Sim.Step(w, new Wait(AgentId.Player), 1); // underfoot: noticed
        SurfaceDto? At(ViewDto v) => v.Map.Surface.SingleOrDefault(s => s.I == Index(w, t));
        Assert.Equal(0.8, At(Parse(h.View()))!.GrazedLevel, 2);

        var m = Map.Of(w);
        p.Tile = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(f => m.TerrainAt(f).IsPassable() && m.SiteAt(f) == null && Math.Abs(f.X - t.X) + Math.Abs(f.Y - t.Y) > 2 * Sight.MaxTiles);
        p.Crossing = null;
        Sim.Step(w, new Wait(AgentId.Player), 1);
        ((ForageState)Pools.StateOf(w, id)!).Grazed.Clear(); // grown back while nobody looked

        var loaded = new GameHost();
        var v = Parse(loaded.Load(h.Save()));
        Assert.DoesNotContain(Index(w, t), v.Map.Visible);
        Assert.Equal(0.8, At(v)!.GrazedLevel, 2);

        (p.Tile, p.Crossing) = (home, null);
        Sim.Step(w, new Wait(AgentId.Player), 1);
        Assert.Equal(0, At(Parse(h.View()))?.GrazedLevel ?? 0);
    }

    /// Regression: the page keeps nothing across a load, so a tile seen under snow, then out of sight while the snow went,
    /// must still show that snow after a save and load, not the bare ground there now.
    [Fact]
    public void Ground_out_of_sight_is_as_last_seen_after_a_save_and_load_not_as_it_is_now()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var t = InSightOfPlayer(w);
        Sim.Step(w, new Wait(AgentId.Player), Memories.GlanceMinutes); // ground is kept once it has lived any time
        Snow(w, t, 0.4);
        Sim.Step(w, new Wait(AgentId.Player), Memories.GlanceMinutes); // the next look sees it
        double seenCm = Math.Round(Ground.Underfoot(w, t).SnowDepthM * 100, 1);
        Assert.True(seenCm > 30, $"{seenCm} cm");

        var m = Map.Of(w);
        p.Tile = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(f => m.TerrainAt(f).IsPassable() && m.SiteAt(f) == null && Math.Abs(f.X - t.X) + Math.Abs(f.Y - t.Y) > 2 * Sight.MaxTiles);
        p.Crossing = null;
        Sim.Step(w, new Wait(AgentId.Player), 1);
        EditGround(w, t, g => g.Layers.RemoveAll(l => l.Material == SurfaceMaterial.Snow)); // gone while nobody looked

        var loaded = new GameHost();
        var v = Parse(loaded.Load(h.Save()));
        Assert.DoesNotContain(Index(w, t), v.Map.Visible);
        Assert.Equal(0, Ground.Underfoot(loaded.World, t).SnowDepthM);
        var remembered = v.Map.Surface.Single(s => s.I == Index(w, t));
        Assert.Equal(seenCm, remembered.SnowCm);
    }

    // ---- routes and prints on the map ----

    static void Tread(World w, TileId a, TileId b, double trodden) => w.Trails[new EdgeId(a, b)] = new EdgeTrodden(trodden, w.Minute);

    static TileId NeighbourInSight(World w, TileId t)
    {
        var inSight = Sight.InView(w, w.Agent(AgentId.Player)).ToHashSet();
        return new[] { Direction.East, Direction.South, Direction.West, Direction.North }.Select(d => Map.Step(t, d))
            .First(n => inSight.Contains(n) && Map.Of(w).TerrainAt(n).IsPassable());
    }

    static (int, int, int, int, string) Trail(TileId a, TileId b, string tier)
    {
        var e = new EdgeId(a, b);
        return (e.A.X, e.A.Y, e.B.X, e.B.Y, tier);
    }

    static List<(int, int, int, int, string)> Sent(ViewDto v) => [.. v.Map.Trails.Select(t => (t.Ax, t.Ay, t.Bx, t.By, t.Tier))];

    /// A route in sight is drawn as it is, even worn on since the last look; out of sight, as last seen,
    /// after a save and load too. A route never seen is not drawn.
    [Fact]
    public void Routes_on_the_map_are_as_they_are_in_sight_and_as_last_seen_out_of_sight()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var a = InSightOfPlayer(w);
        var b = NeighbourInSight(w, a);
        Tread(w, a, b, Tracks.PathAt + 0.05);
        Sim.Step(w, new Wait(AgentId.Player), Memories.GlanceMinutes);
        Tread(w, a, b, Tracks.TrailAt + 0.05); // after the look
        Assert.Contains(Trail(a, b, "trail"), Sent(Parse(h.View())));

        var m = Map.Of(w);
        p.Tile = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(f => m.TerrainAt(f).IsPassable() && m.SiteAt(f) == null && Math.Abs(f.X - a.X) + Math.Abs(f.Y - a.Y) > 2 * Sight.MaxTiles);
        p.Crossing = null;
        Sim.Step(w, new Wait(AgentId.Player), 1);
        var far = Enumerable.Range(0, m.Width).Select(x => new TileId(x, m.Height - 1)).First(t => !Memory.Of(p).Explored!.Contains(t));
        Tread(w, far, Map.Step(far, Direction.North), Tracks.TrailAt + 0.05); // never seen

        var v = Parse(new GameHost().Load(h.Save()));
        Assert.DoesNotContain(Index(w, a), v.Map.Visible);
        Assert.Contains(Trail(a, b, "path"), Sent(v));
        Assert.DoesNotContain(v.Map.Trails, t => t.Ax == far.X && t.Ay == far.Y - 1);
        bool Known(int x, int y) => v.Map.Known[y * v.Map.Width + x] != MapView.UnknownCode;
        Assert.All(v.Map.Trails, t =>
        {
            Assert.True(Known(t.Ax, t.Ay) && Known(t.Bx, t.By), $"{t} has an end never seen");
            Assert.Equal(1, Math.Abs(t.Ax - t.Bx) + Math.Abs(t.Ay - t.By));
        });
        Assert.Equal(Sent(v).Order(), Sent(v).Distinct().Order());
    }

    /// Prints in sight carry what the page lays them out by: maker, heading, traffic, its pattern and freshness.
    [Fact]
    public void Prints_carry_their_heading_pattern_and_freshness()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var here = w.Agent(AgentId.Player).Tile;
        var west = Map.Step(here, Direction.West);
        for (int i = 0; i < 3; i++) Tracks.RecordMove(w, west, here, Species.Wolf);
        Memories.Receipt(w, w.Agent(AgentId.Player), here); // the minute's look underfoot
        var t = Parse(h.View()).Map.Tracks.Single(t => t.X == here.X && t.Y == here.Y && t.Maker == "wolf" && t.Print == "paw");
        Assert.Equal("east", t.Heading);
        Assert.Equal("heading", t.Pattern);
        Assert.Equal(3, t.Traffic);
        Assert.InRange(t.FreshnessPct, 0.9, 1);
    }

    /// Prints are sent only as the player noticed them: a few caribou's prints are not made out from further than a few
    /// tiles, wherever they lie.
    [Fact]
    public void Prints_beyond_noticing_are_not_sent()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var here = w.Agent(AgentId.Player).Tile;
        var m = Map.Of(w);
        var far = Enumerable.Range(1, 20).Select(d => new TileId(here.X + 5 + d, here.Y))
            .First(t => m.InBounds(t) && m.TerrainAt(t).IsPassable() && m.TerrainAt(Map.Step(t, Direction.East)).IsPassable());
        for (int i = 0; i < 5; i++) Tracks.RecordMove(w, Map.Step(far, Direction.East), far, Species.Caribou);
        Memories.Glance(w, w.Agent(AgentId.Player));
        var v = Parse(h.View());
        Assert.NotEmpty(Tracks.Read(w, far));
        Assert.DoesNotContain(v.Map.Tracks, t => t.X == far.X && t.Y == far.Y);
        Assert.All(v.Map.Tracks, t => Assert.Contains(t.Y * m.Width + t.X, v.Map.Visible));
    }

    /// terrain-core.js's renderer knows these codes and throws on any other: every value the Sim can
    /// send must be one of them.
    [Fact]
    public void Every_route_and_print_code_is_one_the_page_draws()
    {
        string[] tiers = ["trace", "path", "trail"], headings = ["north", "east", "south", "west"],
            patterns = ["heading", "northsouth", "eastwest", "mixed"], prints = ["boot", "paw", "hoof", "hare", "bird"];
        Assert.All(Enum.GetValues<TrailTier>().Where(t => t != TrailTier.None), t => Assert.Contains(Words.Code(t), tiers));
        Assert.All(Enum.GetValues<Direction>(), d => Assert.Contains(Words.Code(d), headings));
        Assert.All(Enum.GetValues<TrafficPattern>(), p => Assert.Contains(Words.Code(p), patterns));
        Assert.All(Enum.GetValues<Species>(), s => Assert.Contains(Words.PrintOf(s), prints));
    }

    /// The used scenario shows worked, grazed and picked ground on forest, plain, marsh and hills, and felled forest,
    /// as the page's screenshots of it need.
    [Fact]
    public void The_used_scenario_shows_each_kind_of_used_ground_on_each_terrain_that_can_have_it()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "used"));
        var m = Map.Of(h.World);
        var shown = v.Map.Surface.Where(s => v.Map.Visible.Contains(s.I))
            .SelectMany(s => new[] { ("worked", s.WorkedLevel), ("grazed", s.GrazedLevel), ("felled", s.FelledLevel), ("picked", s.PickedLevel) }
                .Where(k => k.Item2 > 0).Select(k => (Terrain: m.TerrainAt(new TileId(s.I % v.Map.Width, s.I / v.Map.Width)), Kind: k.Item1)))
            .ToHashSet();
        foreach (var terrain in new[] { Terrain.Forest, Terrain.Plain, Terrain.Marsh, Terrain.Hills })
            foreach (var kind in new[] { "worked", "grazed", "picked" })
                Assert.True(shown.Contains((terrain, kind)), $"no {kind} on {terrain}: {string.Join(", ", shown)}");
        Assert.Contains((Terrain.Forest, "felled"), shown);
    }

    /// The trails scenario opens in winter beside a worn route and grazing ground,
    /// with a person's, a hare's, wolves' and caribou's prints in sight.
    [Fact]
    public void The_trails_scenario_opens_beside_routes_and_prints()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "trails"));
        Assert.Equal("Winter", v.Clock.Season);
        Assert.Equal(new[] { "path", "trace", "trail" }, v.Map.Trails.Select(t => t.Tier).Distinct().Order());
        Assert.True(v.Map.Trails.Count > 20, $"{v.Map.Trails.Count} routes");
        Assert.Equal(new[] { "caribou", "hare", "human", "wolf" }, v.Map.Tracks.Select(t => t.Maker).Distinct().Order());
    }

    /// The weather view names the front the sky is in, in words, and gives no forecast.
    [Fact]
    public void The_clock_names_the_front()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "dusk"));
        Assert.Equal(Names.Title(Weather.At(h.World, h.World.Minute).Front), v.Clock.Front);
        foreach (var front in Enum.GetValues<FrontType>()) Assert.Matches("^[A-Z][a-z ]+$", Names.Title(front));
    }

    /// The page's sound reads what falls from the sky and how hard from the clock, as the sky has it.
    [Fact]
    public void The_clock_says_what_falls_and_how_hard()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(h.View());
        var sky = Weather.At(h.World, h.World.Minute);
        Assert.Equal(Words.Code(sky.Precipitation), v.Clock.Falling);
        Assert.Equal(Math.Round(sky.PrecipitationPct, 2), v.Clock.FallingPct);
        Assert.InRange(v.Clock.FallingPct, 0, 1);
    }

    /// The dusk scenario opens in a winter evening with the light going, not yet dark.
    [Fact]
    public void The_dusk_scenario_opens_with_the_light_going()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "dusk"));
        Assert.Equal(16 * 60 + 30, v.Clock.MinuteOfDay);
        Assert.InRange(v.Clock.DaylightLevel, 0.05, 0.9);
        Assert.InRange(v.Clock.DaylightLeftMinutes, 1, 30);
        Assert.False(Work.TooDarkToWork(h.World, h.World.Agent(AgentId.Player)));
    }

    /// The night-fire scenario opens in the dark beside a fire: the sky shows night, and the fire lights the work.
    [Fact]
    public void The_nightfire_scenario_opens_dark_beside_a_fire_that_lights_the_work()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "nightfire"));
        Assert.Equal(0, v.Clock.DaylightLevel);
        Assert.Equal(0, v.Clock.DaylightLeftMinutes);
        Assert.Null(Sim.Refusal(h.World, new Make(AgentId.Player, "crude_edge")));
        var pit = h.World.Fires.Values.Single();
        PlaceMarkDto Mark() => Parse(h.View()).Map.Places.Single(p => p.Fire != null);
        Assert.Equal(Fire.LightTiles(pit), Mark().FireLightTiles);
        Assert.True(Mark().FireLightTiles > 1);
        (pit.HasEmbers, pit.EmberHoursRemaining) = (true, 1);
        Assert.Equal(("Embers", 0.0), (Mark().Fire, Mark().FireLightTiles));
    }

    /// The map never tells how a fire out of sight burns now: it is marked as last seen, and lights nothing.
    [Fact]
    public void A_remembered_fire_out_of_sight_is_marked_but_lights_nothing()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        Scenarios.Apply(h, "nightfire");
        var (w, me) = (h.World, h.World.Agent(AgentId.Player));
        var away = new TileId(me.Tile.X + 5, me.Tile.Y);
        Assert.False(Sight.InSight(w, me, away));
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = away, BurningKg = { [Resource.BirchBranch] = 0.5 } };
        Memory.Of(me).Places[away] = new TileMemory { SeenMinute = w.Minute - 60, Fire = FirePhase.Steady };
        var mark = Parse(h.View()).Map.Places.Single(p => (p.X, p.Y) == (away.X, away.Y));
        Assert.Equal(("Steady", 0.0), (mark.Fire, mark.FireLightTiles));
    }

    /// A lit torch is told of the player and of whoever they see carrying one now, never of someone out of sight: the map
    /// lights its carrier.
    [Fact]
    public void A_lit_torch_is_told_of_whoever_is_seen_carrying_it()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        Assert.Equal(0, Parse(h.View()).TorchLightTiles);
        var v = Parse(Scenarios.Apply(h, "torchlight"));
        Assert.True(v.TorchLightTiles > 0);
        Assert.DoesNotContain(v.Map.Sightings, s => s.TorchLightTiles > 0);

        var w = h.World;
        var me = w.Agent(AgentId.Player);
        var companion = w.Agents.Values.First(a => a.Species == Species.Human && a.Id != AgentId.Player);
        Assert.Equal(me.Tile, companion.Tile);
        w.Fires.Values.Single(f => f.CarriedBy == AgentId.Player).CarriedBy = companion.Id;
        v = Parse(h.View());
        Assert.Equal(0, v.TorchLightTiles);
        var carrier = Assert.Single(v.Map.Sightings, s => s.TorchLightTiles > 0);
        Assert.Equal((me.Tile.X, me.Tile.Y), (carrier.X, carrier.Y));

        Run(h, v.Walk.First(x => x.Refused == null));
        var inView = Sight.InView(w, me).ToHashSet();
        companion.Tile = Enumerable.Range(0, Map.Of(w).Width).Select(x => new TileId(x, 0)).First(t => !inView.Contains(t));
        Assert.True(Fire.HoldsLitTorch(w, companion.Id));
        Assert.DoesNotContain(Parse(h.View()).Map.Sightings, s => s.TorchLightTiles > 0);
    }

    /// Frostbite is told in the journal, so its line needs an icon like any other: without one, the act that brought it threw.
    [Fact]
    public void Frostbite_is_a_journal_line_with_an_icon()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var me = h.World.Agent(AgentId.Player);
        var told = Narration.ForPlayer(h.World, new Frostbitten(h.World.Minute, me.Id, me.Tile, "Left Arm", InjurySite.Hand));
        Assert.Equal(("bad", "ui/effects"), Words.Log(told!) is var line ? (line.Kind, line.Icon) : default);
    }

    /// The buried scenario opens on a found stock under the snow: its line says buried, and digging out is its action.
    [Fact]
    public void The_buried_scenario_opens_on_a_buried_find_with_digging_out_as_its_action()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "buried"));
        var find = Assert.Single(v.LocationFeatures, f => f.Conditions.Any(c => c.Name == "buried"));
        Assert.True(find.Conditions.Single(c => c.Name == "buried").Blocking);
        Assert.Equal("Dig it out", find.Menu.Single(m => m.Id == find.Action).Label);
    }

    /// The frozen-in scenario opens on a carcass frozen to the ground: its line says frozen in, and breaking it free is its action.
    [Fact]
    public void The_frozenin_scenario_opens_on_a_frozen_carcass_with_breaking_it_free_as_its_action()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "frozenin"));
        var carcass = Assert.Single(v.LocationFeatures, f => f.Conditions.Any(c => c.Name == "frozen in"));
        Assert.True(carcass.Conditions.Single(c => c.Name == "frozen in").Blocking);
        Assert.Equal("Break it free", carcass.Menu.Single(m => m.Id == carcass.Action).Label);
    }

    /// The winter scenario opens in mid-January on snow.
    [Fact]
    public void The_winter_scenario_opens_on_snow()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var v = Parse(Scenarios.Apply(h, "winter"));
        Assert.Equal("Winter", v.Clock.Season);
        var inSight = v.Map.Visible.ToHashSet();
        Assert.True(v.Map.Surface.Count(s => inSight.Contains(s.I) && s.SnowCm >= 15) > inSight.Count / 2,
            $"{v.Map.Surface.Count(s => inSight.Contains(s.I) && s.SnowCm >= 15)} of {inSight.Count} in sight under full snow");
    }

    /// A tile in sight shows its ground as it is now, not as the last look left it.
    [Fact]
    public void Ground_in_sight_is_the_ground_as_it_is_now()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var t = InSightOfPlayer(w);
        Sim.Step(w, new Wait(AgentId.Player), Memories.GlanceMinutes);
        var remembered = Memory.Of(w.Agent(AgentId.Player)).Explored!.At(t)!.Value;
        Assert.Equal(w.Minute, remembered.SeenMinute);
        Snow(w, t, 0.4); // after the look: memory says otherwise
        Assert.True(remembered.Surface.SnowDepthM < 0.1);

        var v = Parse(h.View());
        Assert.Contains(Index(w, t), v.Map.Visible);
        Assert.Equal(Math.Round(Ground.Underfoot(w, t).SnowDepthM * 100, 1), v.Map.Surface.Single(s => s.I == Index(w, t)).SnowCm);
        int width = Map.Of(w).Width;
        foreach (var i in v.Map.Visible)
        {
            var g = Ground.Underfoot(w, new TileId(i % width, i / width));
            var s = v.Map.Surface.SingleOrDefault(x => x.I == i);
            Assert.Equal(Math.Round(g.SnowDepthM * 100, 1), s?.SnowCm ?? 0);
            Assert.Equal(Math.Round(g.WaterDepthM * 100, 1), s?.WaterCm ?? 0);
        }
    }

    /// The map says which lakes are ice, from the Sim: open in July, frozen in January, and out of
    /// sight as they were when last seen.
    [Fact]
    public void The_map_marks_a_lake_open_in_July_and_frozen_in_January_as_last_seen()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var m = Map.Of(w);
        var p = w.Agent(AgentId.Player);
        var all = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y))).ToList();
        bool Land(TileId t) => m.InBounds(t) && m.TerrainAt(t) is not (Terrain.Water or Terrain.Mountain or Terrain.DeepWater) && m.CaveAt(t) == Cave.None;
        TileId? Shore(TileId t) => Enum.GetValues<Direction>().Select(d => Map.Step(t, d)).Where(Land).Cast<TileId?>().FirstOrDefault();
        var lake = all.First(t => m.TerrainAt(t) == Terrain.Water && m.SiteAt(t) == null && m.CaveAt(t) == Cave.None && Shore(t) != null);
        var shore = Shore(lake)!.Value;
        var far = all.First(f => m.TerrainAt(f).IsPassable() && m.SiteAt(f) == null && Math.Abs(f.X - lake.X) + Math.Abs(f.Y - lake.Y) > 2 * Sight.MaxTiles);
        void Look(TileId at)
        {
            p.Tile = at;
            p.Crossing = null;
            Sim.Step(w, new Wait(AgentId.Player), Memories.GlanceMinutes);
        }

        Look(shore);
        var july = Parse(h.View());
        Assert.Contains(Index(w, lake), july.Map.Visible);
        Assert.DoesNotContain(Index(w, lake), july.Map.FrozenWater);

        Look(far);
        w.Minute = 198 * 1440L; // 15 January, as the winter scenario
        Sim.Step(w, new Wait(AgentId.Player), 1);
        var unseen = Parse(h.View());
        Assert.DoesNotContain(Index(w, lake), unseen.Map.Visible);
        Assert.DoesNotContain(Index(w, lake), unseen.Map.FrozenWater); // remembered open, as it was in July

        Look(shore);
        var january = Parse(h.View());
        Assert.Contains(Index(w, lake), january.Map.FrozenWater);
        Assert.All(january.Map.FrozenWater, i => Assert.Contains(january.Map.Known[i], "WD"));
    }

    // ---- the forage screen, and every timed verb run in chunks ----

    /// The companion in sight reads as seen this minute in every view, not as of the last look: the map drew it
    /// "here now" and "Xm ago" by turns while it stood in plain view.
    [Fact]
    public void Someone_in_sight_is_seen_now_in_every_view()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        int checkedViews = 0;
        for (int i = 0; i < 6; i++)
        {
            v = Run(h, Find(v, x => x.Kind == "wait", "wait"));
            var map = v.Map!;
            foreach (var s in map.Sightings.Where(s => s.Name != null && map.Visible.Contains(s.Y * map.Width + s.X)))
            {
                Assert.Equal(v.Minute, s.Minute);
                checkedViews++;
            }
        }
        Assert.True(checkedViews > 0, "the companion should be in sight of camp");
    }

    static VerbDto ForageVerb(ViewDto v) => Find(v, x => x.Kind == "gather" && x.Durations != null && x.Label.StartsWith("Forage", StringComparison.Ordinal) && !x.Label.Contains(" for "), "forage");

    [Fact]
    public void The_camp_shows_its_forage_ground_with_a_verb_for_each_focus_and_keep_walking()
    {
        var v = Parse(new GameHost().NewGame(Seed));
        var f = v.Forage!;
        Assert.Null(f.Quality); // not foraged here yet
        Assert.Equal("anything", f.Foci[^1].Focus);
        Assert.All(f.Foci, x => Assert.Contains(AllVerbs(v), verb => verb.Id == x.Verb));
        Assert.Contains(AllVerbs(v), verb => verb.Id == f.WalkVerb && verb.Kind == "walkabout");
        Assert.Equal([15, 30, 60], ForageVerb(v).Durations!);
    }

    [Fact]
    public void A_forage_runs_for_the_minutes_chosen_in_chunks_as_one_search_and_shows_its_finds()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        long start = v.Minute;
        v = Parse(h.Act($$"""{"verb":"{{ForageVerb(v).Id}}","minutes":60}"""));
        int views = 0;
        for (; v.Underway is { Finished: false }; views++) v = Parse(h.Act("""{"advance":5}"""));
        Assert.True(views > 5, "a forage should come back as many views");
        Assert.Equal(start + 60, v.Minute);
        Assert.Single(v.Log, l => l.Icon == "ui/foraging" && l.Minute > start);
        Assert.NotNull(v.Underway!.Finds);
        Assert.All(v.Underway.Finds!, x => Assert.Matches(@"^(×\d+|<?[\d.]+ (g|kg|L))$", x.Quantity)); // each find's own count or measure, not one summed kg
        Assert.NotNull(v.Forage!.Quality); // foraged here now: the ground has its word
    }

    [Fact]
    public void A_forage_refuses_a_length_it_does_not_offer()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        Assert.Throws<ArgumentException>(() => h.Act($$"""{"verb":"{{ForageVerb(v).Id}}","minutes":45}"""));
    }

    [Fact]
    public void A_stop_ends_a_forage_at_the_minute_it_was_pressed_with_what_it_found()
    {
        var h = new GameHost();
        var v = Parse(h.NewGame(Seed));
        long start = v.Minute;
        Parse(h.Act($$"""{"verb":"{{ForageVerb(v).Id}}","minutes":60}"""));
        Parse(h.Act("""{"advance":7}"""));
        v = Parse(h.Act("""{"advance":6}"""));
        long pressed = v.Minute;
        v = Parse(h.Act("""{"stop":true}"""));
        Assert.Equal(pressed, v.Minute);
        Assert.Equal(13, pressed - start);
        Assert.True(v.Underway!.Finished);
        Assert.Equal("stopped", v.Underway.Outcome);
        Assert.Single(v.Log, l => l.Icon == "ui/foraging" && l.Minute > start);
        h.Save(); // nothing held over: the search has ended
    }

    /// The body read-out shows hunger, thirst and tiredness with their severities, read from the stores.
    [Fact]
    public void The_body_shows_each_deprivation_with_its_severity()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var b = h.World.Agent(AgentId.Player).Body;
        (b.CaloriesKcal, b.HydrationMl, b.SleepDebtMinutes) = (0, 0.25 * Body.MaxHydrationMl, 48 * 60);
        var shown = Parse(h.View()).Body.Effects.ToDictionary(e => e.Name, e => e.Severity);
        Assert.Equal(0.5, shown["Thirsty"]);
        Assert.Equal(1, shown["Tired"]);
        Assert.Equal(1, shown["Hungry"]); // the pang at full: an empty stomach
    }
}
