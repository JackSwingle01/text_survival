using static TestKit;

namespace Survival.Tests;

/// Verbs.At: the one answer to "what can I do here" (emergent-world-design §3.5), read by the CLI,
/// the UI host and these tests alike.
public class VerbsTests
{
    static readonly AgentId P = AgentId.Player;

    [Fact]
    public void Wash_IsOfferedOnlyWhileDirtyOrBloody()
    {
        var w = Camp(out _);
        Assert.DoesNotContain(Verbs.At(w, P).Tile, v => v.Activity is Wash);
        Effects.Set(w.Agent(P).Body, EffectKind.Dirty, 0.3);
        Assert.Contains(Verbs.At(w, P).Tile, v => v.Activity is Wash);
    }

    /// Putting down part of a stack: whole pieces, the smallest parts first and the whole last; the verb names its item.
    [Fact]
    public void PutDown_OffersPartsOfTheStack_AndAChosenPartMovesOnlyThat()
    {
        var w = Camp(out _);
        var pack = Items.Pack(w, P);
        Items.AddPieces(pack, Resource.Stick, [0.1, 0.1, 0.1]);
        int had = Items.Count(pack, Resource.Stick);
        var put = Verbs.At(w, P).Pack.Single(v => v.Activity is PutDown { Into: null, Resource: Resource.Stick });
        Assert.Equal(Resource.Stick, put.Resource);
        Assert.Equal(put.Activity, put.Variants![^1].Activity); // the whole is the last, and the verb's own
        Sim.Step(w, put.Variants[0].Activity, 5);
        Assert.Equal(had - 1, Items.Count(pack, Resource.Stick));
    }

    [Fact]
    public void Sleep_OffersItsLengths_AndNoOtherTileVerbButTheHuntDoes()
    {
        var tile = Verbs.At(Camp(out _), P).Tile;
        var sleep = tile.Single(v => v.Activity is Sleep);
        Assert.Equal(Verbs.SleepDurations, sleep.Durations);
        Assert.Contains(sleep.Minutes, sleep.Durations!);
        Assert.All(tile.Where(v => v.Activity is not (Sleep or HuntSmallGame)), v => Assert.Null(v.Durations));
    }

    [Fact]
    public void AtCamp_TheTileVerbs_AreWaitSleep_AndAWalkEachWay()
    {
        var w = Camp(out _);
        var here = Verbs.At(w, P);
        Assert.Equal(new Activity[] { new Wait(P), new Sleep(P) },
            here.Tile.Where(v => v.Activity is Wait or Rest or Sleep).Select(v => v.Activity));
        Assert.Equal(new[] { Direction.North, Direction.East, Direction.South, Direction.West },
            here.Walk.Select(v => ((Travel)v.Activity).Dir));
    }

    /// A wait is for a fire to build or meat to cook: ten minutes. Rest is for animals and NPCs, never offered:
    /// it lives the same minute as a wait (the same Hold) and repays no sleep.
    [Fact]
    public void Wait_IsTenMinutes_AndThePlayerIsNeverOfferedRest()
    {
        var here = Verbs.At(Camp(out _), P);
        Assert.Equal(10, here.Tile.Single(v => v.Activity is Wait).Minutes);
        Assert.DoesNotContain(here.All, v => v.Activity is Rest);
    }

    /// An NPC rests by its fire as it chooses from its verbs (#472): Rest is offered to an NPC, and still to no player.
    [Fact]
    public void AnNpc_IsOfferedRest_ThePlayerIsNot()
    {
        var w = Camp(out _);
        var npc = Npc.Spawn(w, w.Agent(P).Tile);
        Assert.Contains(Verbs.At(w, npc).Tile, v => v.Activity == new Rest(npc) && v.Allowed);
        Assert.DoesNotContain(Verbs.At(w, P).All, v => v.Activity is Rest);
    }

    /// Every verb listed, run on a copy of the world, is refused exactly when it says it is, with
    /// the same words; and listing them changes nothing. A walk that can start runs its whole trip,
    /// to check the minutes it lists; every other verb runs one minute. That is all the check reads:
    /// a refusal comes before any minute passes, and Step does not read the minutes it is given
    /// until an activity has lived its first.
    internal static void AssertEveryVerbIsTrue(World w, AgentId who)
    {
        string before = Save.ToJson(w);
        var verbs = All(Verbs.At(w, who)).ToList();
        Assert.Equal(before, Save.ToJson(w));
        Assert.NotEmpty(verbs);
        // A fight move's variants are its cells: each is a move of its own, so each is checked too.
        var checks = verbs.Concat(verbs.Where(v => v.Activity is Fight).SelectMany(v => v.Variants ?? [])
            .Select(x => new Verb($"{x.Label}", x.Activity, 1, x.Refused))).ToList();
        foreach (var v in checks)
        {
            var copy = TestWorlds.Load(before);
            copy.GeneratedMap = Map.Of(w); // never saved: the seed's own terrain, which a load would generate again for every verb
            copy.GroundCache = w.GroundCache == null ? null : new(w.GroundCache); // never saved: a scene's ground (TestKit.EditGround)
            int minutes = v.Activity is Travel && v.Allowed ? v.Minutes : 1; // a walk to its end; anything else its first minute
            var result = Sim.Step(copy, v.Activity, minutes);
            if (v.Refused?.Reason != null) Assert.True(result.MinutesElapsed == 0 && result.Reason == v.Refused?.Reason,
                $"{v.Label}: listed refused '{v.Refused}', Step said '{result.Reason}' after {result.MinutesElapsed} min");
            else Assert.True(result.MinutesElapsed > 0, $"{v.Label}: listed allowed, Step refused '{result.Reason}'");
            // A walk that can start says how long it takes: exactly the crossing Step makes.
            if (v.Activity is Travel && v.Allowed)
                Assert.True(result.Stop != Traversal.Arrived && result.Stop != Traversal.CrossedThePassReason || result.MinutesElapsed == v.Trip!.TotalMinutes,
                    $"{v.Label}: listed {v.Trip!.TotalMinutes} min, took {result.MinutesElapsed}");
        }
    }

    static IEnumerable<Verb> All(Here here) => here.All;

    [Fact]
    public void EveryVerb_AtTheStart_IsRefusedExactlyWhenStepRefusesIt()
    {
        var w = Camp(out _);
        Sim.Step(w, new Wait(P), 1);
        AssertEveryVerbIsTrue(w, P);
    }

    /// Lame, every walk is listed refused, with the words Step refuses it with (a whole body: the test above).
    [Fact]
    public void ALameBody_IsListedRefusedToWalk_ExactlyWhenStepRefusesIt()
    {
        var w = Camp(out _);
        Sim.Step(w, new Wait(P), 1);
        foreach (var leg in w.Agent(P).Body.Regions.Where(r => r.Name.EndsWith("Leg")))
            foreach (var layer in leg.Layers) Body.SetCondition(w.Agent(P).Body, layer, 0);
        Assert.All(Verbs.At(w, P).Walk, v => Assert.IsType<MissingFaculty>(v.Refused?.Missing));
        AssertEveryVerbIsTrue(w, P);
    }

    /// Against the map's edge and the mountain wall a walk is listed, refused with the map's reason.
    [Fact]
    public void AWalkIntoTheMountains_IsListed_RefusedWithTheMapsReason()
    {
        var w = Camp(out _);
        var m = Map.Of(w);
        var wall = Enumerable.Range(1, m.Height - 1).SelectMany(y => Enumerable.Range(0, m.Width).Select(x => new TileId(x, y)))
            .First(t => m.TerrainAt(t).IsPassable() && !m.TerrainAt(Map.Step(t, Direction.North)).IsPassable());
        w.Agent(P).Tile = wall;
        var north = Verbs.At(w, P).Walk.Single(v => v.Activity == new Travel(P, Direction.North));
        Assert.Equal(Map.Blocked(m, wall, Map.Step(wall, Direction.North)), north.Refused?.Reason);
        Assert.NotNull(north.Refused);
        AssertEveryVerbIsTrue(w, P);
    }

    static readonly Direction[] Directions = [Direction.North, Direction.East, Direction.South, Direction.West];

    /// The player kills a caribou on this tile with a spear in hand: the fight's own aftermath leaves the carcass.
    static Carcass PlayerKill(World w, TileId tile)
    {
        var caribou = Agents.Spawn(w, Species.Caribou, tile);
        var spear = Items.Make("wooden_spear");
        Items.Pack(w, P).Gear.Add(spear);
        var enc = Combat.Create(w, [new Fighter(P) { Weapon = spear }], [new Fighter(caribou)], tile, 2, Awareness.Engaged, Awareness.Unaware);
        TestKit.BleedTo(w.Agent(caribou).Body);
        Combat.Finish(w, enc, []);
        return w.Tiles[tile].Carcasses!.MaxBy(c => c.Id)!;
    }

    /// A pile of one thing shows taking it as its action; a pile of two is Interact.
    [Fact]
    public void APile_OffersTakingEachThingInIt()
    {
        var w = Camp(out _);
        TestKit.Supply(w);
        Items.Pack(w, P).Gear.Add(Items.Make("large_bag")); // a walk at a light load: a slow one's price drifts as the body tires on the way
        // Whole logs: what went down is what is offered back, all of it.
        Sim.Step(w, new PutDown(P, Resource.PineBranch, 2), 1);
        double pine = Items.Have(Items.PileAt(w, Map.Of(w).Camp), Resource.PineBranch);
        Assert.Equal(new PickUp(P, Resource.PineBranch, pine), Listed(w, LocationFeatureKind.Pile).Action!.Activity);
        Sim.Step(w, new PutDown(P, Resource.BirchBranch, 3), 1);
        double birch = Items.Have(Items.PileAt(w, Map.Of(w).Camp), Resource.BirchBranch);
        var pile = Listed(w, LocationFeatureKind.Pile);
        Assert.True(pile.Interact);
        Assert.Equal(new Activity[] { new PickUp(P, Resource.PineBranch, pine), new PickUp(P, Resource.BirchBranch, birch) }, pile.Menu.Select(v => v.Activity));
        AssertEveryVerbIsTrue(w, P);
    }

    /// With no pit, lighting one is a tile verb, the best starter and tinder in the pack, with its odds.
    /// A pit is a thing with several verbs: fuel for each fuel carried, melting snow, and lighting it
    /// again once it is out.
    [Fact]
    public void TheFire_IsATileVerbToLight_ThenAPitWithAMenu()
    {
        var w = Camp(out var camp);
        TestKit.Supply(w);
        TestKit.EditGround(w, camp, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.1 }));
        Items.Pack(w, P).Gear.Add(Items.Make("large_bag")); // a walk at a light load: a slow one's price drifts as the body tires on the way
        Sim.Step(w, new Wait(P), 1);
        var light = Verbs.At(w, P).Tile.Single(v => v.Activity is StartFire);
        // Kindling in whole sticks, lightest first, up to a kilo.
        Assert.Equal(new StartFire(P, ToolType.FireStriker, Resource.BirchBark, 0.05, Items.WouldMoveKg(Items.Pack(w, P), Resource.Stick, 1.0)), light.Activity);
        var odds = Fire.StartOdds(w, w.Agent(P), ToolType.FireStriker, Resource.BirchBark);
        Assert.Equal(odds.TotalPct, light.Odds!.TotalPct);
        Assert.Equal(odds.Terms, light.Odds.Terms);
        AssertEveryVerbIsTrue(w, P);

        for (int i = 0; i < 20 && !(Fire.PitAt(w, camp) is FireId f && Fire.IsActive(w.Fires[f])); i++) Sim.Step(w, light.Activity, 1);
        var here = Verbs.At(w, P);
        Assert.DoesNotContain(here.Tile, v => v.Activity is StartFire); // the pit's own verb now
        var pit = here.LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Fire);
        Assert.True(pit.Interact);
        var fuels = Items.KgByResource(Items.Pack(w, P)).Keys.Where(Fire.IsFuel).ToList();
        Assert.Equal(fuels, pit.Menu.Select(v => v.Activity).OfType<AddFuel>().Select(a => a.Fuel));
        Assert.Contains(pit.Menu, v => v.Activity is PutOn { Recipe: "melt_snow" });
        Assert.Contains(here.Tile, v => v.Activity is LightTorch && v.Allowed);
        AssertEveryVerbIsTrue(w, P);
    }

    /// Water waiting at the fire is offered by its litres (#290).
    [Fact]
    public void WaterWaitingAtTheFire_IsTakenByTheLitre()
    {
        var w = Camp(out var camp);
        var id = new FireId(w.NextFireId++);
        w.Fires[id] = new FireState { Tile = camp };
        w.Fires[id].BurningKg[Resource.BirchFirewood] = 5;
        var station = new StationState();
        Items.Add(station.Ready, Resource.Water, 1.5);
        w.Stations[id] = station;
        var pit = Listed(w, LocationFeatureKind.Fire);
        Assert.Contains(pit.Menu, v => v.Label == "Take 1.5 L water" && v.Activity is TakeFinished);
    }

    /// A thing behind a blocking condition shows it, from Conditions; the action shown is the verb that clears it,
    /// digging out, refused for want of something to dig with.
    [Fact]
    public void ABuriedFind_ShowsItsBlockingCondition_AndDiggingOutAsItsAction()
    {
        var w = Camp(out var camp);
        var m = Map.Of(w);
        var (tile, pool) = Enumerable.Range(1, 60).SelectMany(r => new[] { new TileId(camp.X + r, camp.Y), new TileId(camp.X - r, camp.Y), new TileId(camp.X, camp.Y + r) })
            .Where(t => m.InBounds(t) && m.TerrainAt(t).IsPassable())
            .Select(t => (t, Pools.At(w, t).ToList().FindIndex(p => p is StockPool { RevealAtHours: > 0 }))).First(x => x.Item2 >= 0);
        Memory.Of(w.Agent(P)).Discovered.Add(new PoolId(tile, pool));
        w.Agent(P).Tile = tile;
        Sim.Step(w, new Wait(P), 1);
        var feature = new LocationFeature(LocationFeatureKind.Pool, tile, pool);
        Assert.Empty(Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature == feature).Conditions);
        TestKit.EditGround(w, tile, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 3, CompactionPct = 0.3, FrozenFractionPct = 1 }));

        var find = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature == feature);
        Assert.Equal(Conditions.Of(w, P, feature).Select(c => (c.Kind, c.Name, c.Blocking)), find.Conditions.Select(c => (c.Kind, c.Name, c.Blocking)));
        Assert.Equal((ConditionKind.Buried, "buried", true), (find.Conditions[0].Kind, find.Conditions[0].Name, find.Conditions[0].Blocking));
        Assert.IsType<DigOut>(find.Action!.Activity);
        Assert.Equal(new Refusal(Work.NothingToDigWith, new MissingCapability(Capability.Digging)), find.Action.Refused);
        Assert.All(find.Menu, v => Assert.Equal(Conditions.BuriedReason, v.Refused?.Reason));
        AssertEveryVerbIsTrue(w, P);
        Items.Pack(w, P).Gear.Add(Items.Make("bone_shovel"));
        Assert.Null(Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature == feature).Action!.Refused);
        AssertEveryVerbIsTrue(w, P);
    }

    /// The same rules for anyone: an NPC's list is as true as the player's.
    [Fact]
    public void AnNpcsVerbs_AreAsTrueAsThePlayers()
    {
        var w = Camp(out var camp);
        var npc = Npc.Spawn(w, camp);
        TestKit.Supply(w, npc);
        Sim.Step(w, new Wait(P), 1);
        Assert.DoesNotContain(Verbs.At(w, npc).LocationFeatures, t => t.LocationFeature == LocationFeatures.OfAgent(w, npc));
        Assert.Contains(Verbs.At(w, npc).LocationFeatures, t => t.LocationFeature == LocationFeatures.OfAgent(w, P));
        AssertEveryVerbIsTrue(w, npc);
    }

    /// A herd on the tile is something to hunt: its one verb is the stalk, and taking it opens the fight
    /// with the best weapon in the pack. A person on the tile is no hunt.
    [Fact]
    public void AHerdHere_OffersAHunt_ThatOpensTheStalk()
    {
        var w = Camp(out var camp);
        Sim.Step(w, new Wait(P), 1);
        var npc = Npc.Spawn(w, camp);
        var lead = Agents.SpawnGroup(w, Species.Caribou, camp, 3)[0];
        Items.Pack(w, P).Gear.Add(Items.Make("wooden_spear"));
        var here = Verbs.At(w, P);
        // Three caribou on the tile are one lead, listed under its first.
        Assert.Single(here.LocationFeatures, t => t.LocationFeature.Kind == LocationFeatureKind.Agent && TestKit.IsAnimal(w.Agent(new AgentId(t.LocationFeature.Index))));
        var caribou = here.LocationFeatures.Single(t => t.LocationFeature == LocationFeatures.OfAgent(w, lead));
        Assert.Equal(new Hunt(P, lead), caribou.Action!.Activity);
        Assert.True(caribou.Action.Allowed);
        Assert.All(here.LocationFeatures.Single(t => t.LocationFeature == LocationFeatures.OfAgent(w, npc)).Menu, v => Assert.IsNotType<Hunt>(v.Activity));
        AssertEveryVerbIsTrue(w, P);

        Sim.Step(w, caribou.Action.Activity, caribou.Action.Minutes);
        Assert.Equal("wooden_spear", Combat.UnitOf(Combat.EncounterOf(w, P)!, P).Weapon!.Kind);
    }

    /// In an encounter only the fight moves can start: every other verb is refused as Step refuses it, and each
    /// move, every cell Move offers included, is refused exactly when Step refuses it.
    [Fact]
    public void InAnEncounter_OnlyTheFightMovesCanStart_EachRefusedExactlyWhenStepRefusesIt()
    {
        var w = Camp(out var camp);
        Sim.Step(w, new Wait(P), 1);
        var wolf = Agents.Spawn(w, Species.Wolf, camp);
        Combat.Create(w, [new Fighter(P)], [new Fighter(wolf)], camp, 10, Awareness.Engaged, Awareness.Engaged);
        var here = Verbs.At(w, P);
        Assert.All(here.All.Except(here.Fight), v => Assert.Equal(Sim.InAnEncounter, v.Refused?.Reason));
        Assert.Contains(here.Fight, v => v.Allowed);
        AssertEveryVerbIsTrue(w, P);
    }

    /// The fight moves offered: face each enemy, every action, then Move to a cell in reach; each costs the round.
    [Fact]
    public void InAnEncounter_TheVerbsOfferFacingEachEnemy_EveryAction_AndAMoveToEachCellInReach()
    {
        var w = Camp(out var camp);
        Sim.Step(w, new Wait(P), 1);
        var wolf = Agents.Spawn(w, Species.Wolf, camp);
        var fox = Agents.Spawn(w, Species.Fox, camp);
        var enc = Combat.Create(w, [new Fighter(P)], [new Fighter(wolf), new Fighter(fox)], camp, 10, Awareness.Engaged, Awareness.Engaged);
        var fight = Verbs.At(w, P).Fight;
        Assert.All(fight, v => Assert.Equal(Combat.RoundSeconds, v.Seconds));
        var moves = fight.Select(v => (Fight)v.Activity).ToList();
        var faces = moves.TakeWhile(m => m.Action == CombatAction.Turn).Select(m => m.Target!.Value).ToList();
        Assert.Equal(Combat.Targets(w, enc, Combat.UnitOf(enc, P)).Select(t => t.Index), faces);
        Assert.Equal(Enum.GetValues<CombatAction>().Where(a => a is not (CombatAction.Move or CombatAction.Turn)),
            moves.Skip(faces.Count).SkipLast(1).Select(m => m.Action));
        var move = fight[^1];
        Assert.Equal(new Fight(P, CombatAction.Move), move.Activity);
        var me = Combat.UnitOf(enc, P);
        Assert.NotEmpty(move.Variants!);
        Assert.All(move.Variants!, x => Assert.InRange(me.Position.DistanceTo(((Fight)x.Activity).To!.Value), 0.5, Combat.Allowance(w, me)));
    }

    /// Lame in an encounter, every step is refused, the moves' cells too, as Step refuses them.
    [Fact]
    public void InAnEncounter_ALameBody_IsRefusedEveryStep_ExactlyWhenStepRefusesIt()
    {
        var w = Camp(out var camp);
        Sim.Step(w, new Wait(P), 1);
        var wolf = Agents.Spawn(w, Species.Wolf, camp);
        Combat.Create(w, [new Fighter(P)], [new Fighter(wolf)], camp, 10, Awareness.Engaged, Awareness.Engaged);
        foreach (var leg in w.Agent(P).Body.Regions.Where(r => r.Name.EndsWith("Leg")))
            foreach (var layer in leg.Layers) Body.SetCondition(w.Agent(P).Body, layer, 0);
        var fight = Verbs.At(w, P).Fight;
        Assert.False(fight.Single(v => v.Activity is Fight { Action: CombatAction.Advance }).Allowed);
        Assert.False(fight[^1].Allowed);
        AssertEveryVerbIsTrue(w, P);
    }

    static LocationFeatureVerbs Listed(World w, LocationFeatureKind kind) => Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature.Kind == kind);

    /// A carcass offers butchering three ways: several verbs, so Interact; once begun one way, only that way.
    [Fact]
    public void ACarcass_OffersEachWayToButcherIt_UntilOneIsBegun()
    {
        var w = Camp(out var camp);
        Items.Pack(w, P).Gear.Add(Items.Make("flint_knife"));
        var c = PlayerKill(w, camp);
        Sim.Step(w, new Wait(P), 1);
        var carcass = Listed(w, LocationFeatureKind.Carcass);
        Assert.True(carcass.Interact);
        Assert.Equal(Enum.GetValues<ButcherMode>().Select(mode => (Activity)new Butcher(P, c.Id, mode)), carcass.Menu.Where(v => v.Activity is Butcher).Select(v => v.Activity));
        AssertEveryVerbIsTrue(w, P);

        Sim.Step(w, new Butcher(P, c.Id, ButcherMode.Careful), 5);
        var begun = Listed(w, LocationFeatureKind.Carcass);
        Assert.Equal(new Butcher(P, c.Id, ButcherMode.Careful), begun.Action!.Activity);
        AssertEveryVerbIsTrue(w, P);
    }

    // ---- things here ----

    /// What the person has not found is not there for them; what they know shows its one action.
    [Fact]
    public void TheTilesPools_ShowOnlyTheKnownOnes_AndForageOffersItsFoci_AndKeepWalking()
    {
        var w = Camp(out var start);
        var m = Map.Of(w);
        // The nearest tile with forage and something still hidden.
        var camp = Enumerable.Range(1, 60).SelectMany(r => new[] { new TileId(start.X + r, start.Y), new TileId(start.X - r, start.Y), new TileId(start.X, start.Y + r) })
            .First(t => m.InBounds(t) && m.TerrainAt(t).IsPassable() && Pools.At(w, t) is var ps && ps.Count > 0 && ps[0] is ForagePool
                && ps.Select((_, i) => new PoolId(t, i)).Any(id => !Pools.Knows(w, P, id)));
        w.Agent(P).Tile = camp;
        Sim.Step(w, new Wait(P), 1);
        var pools = Pools.At(w, camp);
        Assert.Contains(pools.Select((_, i) => new PoolId(camp, i)), id => !Pools.Knows(w, P, id)); // something here is still hidden
        var listed = Verbs.At(w, P).LocationFeatures.Where(t => t.LocationFeature.Kind == LocationFeatureKind.Pool).ToList();
        Assert.Equal(pools.Select((_, i) => i).Where(i => Pools.Knows(w, P, new PoolId(camp, i))), listed.Select(t => t.LocationFeature.Index));
        var forage = listed.Single(t => pools[t.LocationFeature.Index] is ForagePool);
        var def = (ForagePool)pools[forage.LocationFeature.Index];
        Assert.True(forage.Interact);
        var general = forage.Menu.Single(v => v.Activity == new Gather(P, forage.LocationFeature.Index));
        Assert.Equal("Forage", general.Label); // not foraged here yet: no word for the ground
        Assert.Equal(Verbs.ForageDurations, general.Durations);
        Assert.Contains(general.Minutes, general.Durations!);
        foreach (var focus in new[] { ForageFocus.Fuel, ForageFocus.Food, ForageFocus.Medicine, ForageFocus.Materials })
            Assert.Equal(def.Items.Any(i => Work.InFocus(i.Resource, focus)), forage.Menu.Any(v => v.Activity is Gather g && g.Focus == focus));
        Assert.Contains(forage.Menu, v => v.Activity is WalkAbout && v.Minutes == Work.WalkAboutMinutes);
        AssertEveryVerbIsTrue(w, P);
    }

    // ---- what you carry, and building ----

    /// The pack's verbs: eat each food, put down each thing, wear each garment carried, take off each
    /// one worn. All of them as true as the rest.
    [Fact]
    public void ThePack_OffersEating_PuttingDown_Wearing_AndTakingOff()
    {
        var w = Camp(out _);
        TestKit.Supply(w);
        var pack = Items.Pack(w, P);
        TestKit.Give(pack, Resource.Berries, 2);
        pack.Gear.Add(Items.Make("fur_chest_wrap"));
        Sim.Step(w, new Wait(P), 1);
        var carried = Verbs.At(w, P).Pack;
        var eat = Assert.Single(carried, v => v.Activity is Eat);
        Assert.Equal(Resource.Berries, ((Eat)eat.Activity).Food);
        Assert.Equal("Eat berries", eat.Label);
        Assert.Equal(Items.KgByResource(pack).Where(x => x.Value > 0).Select(x => x.Key), carried.Select(v => v.Activity).OfType<PutDown>().Select(s => s.Resource));
        Assert.All(carried.Select(v => v.Activity).OfType<PutDown>(), s => Assert.Equal(Items.Have(pack, s.Resource), s.Kg));
        Assert.Equal(new Wear(P, "fur_chest_wrap"), Assert.Single(carried, v => v.Activity is Wear).Activity);
        Assert.Equal(w.Agent(P).Body.Worn.Select(g => g.Kind), carried.Select(v => v.Activity).OfType<TakeOff>().Select(t => t.Gear));
        AssertEveryVerbIsTrue(w, P);
    }

    /// Taking something off puts it in the pack, and wearing it again puts it back on.
    /// With no room in the pack, what is taken off goes on the tile's pile, and the player hears it (#717).
    [Fact]
    public void TakingOff_OntoAFullPack_PutsItOnThePile()
    {
        var w = Camp(out var camp);
        var pack = Items.Pack(w, P);
        TestKit.Give(pack, Resource.Peat, Items.PackRoomKg(pack));
        var boots = w.Agent(P).Body.Worn.Single(g => g.Kind == "worn_hide_boots");
        var r = Sim.Step(w, new TakeOff(P, "worn_hide_boots"), 1);
        Assert.Equal(StepOutcome.Finished, r.Outcome);
        Assert.DoesNotContain(boots, w.Agent(P).Body.Worn);
        Assert.DoesNotContain(boots, pack.Gear);
        Assert.Contains(boots, w.Tiles[camp].Pile!.Gear);
        Assert.True(Items.PackRoomKg(pack) >= -1e-9);
        var dropped = r.Events.OfType<Dropped>().Single(d => d.Who == P);
        Assert.Equal("No room in the pack: worn hide boots left on the ground.", Narration.ForPlayer(w, dropped)?.Text);
    }

    [Fact]
    public void TakingOff_PutsItInThePack()
    {
        var w = Camp(out _);
        var boots = w.Agent(P).Body.Worn.Single(g => g.Kind == "worn_hide_boots");
        var r = Sim.Step(w, new TakeOff(P, "worn_hide_boots"), 1);
        Assert.Equal(StepOutcome.Finished, r.Outcome);
        Assert.DoesNotContain(boots, w.Agent(P).Body.Worn);
        Assert.Contains(boots, Items.Pack(w, P).Gear);
        Assert.Equal("you are not wearing worn hide boots", Sim.Refusal(w, new TakeOff(P, "worn_hide_boots"))?.Reason);
        Sim.Step(w, new Wear(P, "worn_hide_boots"), 1);
        Assert.Contains(boots, w.Agent(P).Body.Worn);
    }

    /// Gear put down lies on the pile, where the pile offers it to take again; of two of a kind the more worn goes
    /// down, the less worn comes up. A pack without room for it refuses the take.
    [Fact]
    public void Gear_PutDown_LiesOnThePile_AndIsTakenAgain()
    {
        var w = Camp(out _);
        var pack = Items.Pack(w, P);
        var (worn, sharp) = (Items.Make("flint_knife", 3), Items.Make("flint_knife"));
        pack.Gear.AddRange([worn, sharp]);
        var put = Assert.Single(Verbs.At(w, P).Pack, v => v.Activity is PutDownGear { Gear: "flint_knife" });
        Assert.Equal(("Put down flint knife", (Activity)new PutDownGear(P, "flint_knife")), (put.Label, put.Activity));
        Assert.Equal(StepOutcome.Finished, Sim.Step(w, put.Activity, 1).Outcome);
        Assert.Equal([sharp], pack.Gear.Where(g => g.Kind == "flint_knife"));
        Sim.Step(w, new PutDownGear(P, "flint_knife"), 1);
        var pile = w.Tiles[w.Agent(P).Tile].Pile!;
        Assert.Contains(worn, pile.Gear);
        Assert.Equal("no flint knife in your pack", Sim.Refusal(w, new PutDownGear(P, "flint_knife"))?.Reason);
        var take = Verbs.At(w, P).LocationFeatures.Single(f => f.LocationFeature.Kind == LocationFeatureKind.Pile).Menu.Single(v => v.Activity is PickUpGear);
        Assert.Equal(("Take flint knife", (Activity)new PickUpGear(P, "flint_knife")), (take.Label, take.Activity));
        AssertEveryVerbIsTrue(w, P);
        Sim.Step(w, take.Activity, 1);
        Assert.Equal([sharp], pack.Gear.Where(g => g.Kind == "flint_knife"));
        TestKit.Give(pack, Resource.Stone, Items.PackRoomKg(pack));
        Assert.IsType<MissingState>(Sim.Refusal(w, new PickUpGear(P, "flint_knife"))?.Missing);
    }

    /// Gear goes into a cache as a resource does, and the cache offers it to take again, as a pile does.
    [Fact]
    public void Gear_PutInACache_IsTakenFromIt()
    {
        var w = Camp(out _);
        var pack = Items.Pack(w, P);
        var knife = Items.Make("flint_knife");
        pack.Gear.Add(knife);
        var id = Caches.Place(w, w.Agent(P).Tile, CacheKind.RockCleft);
        var put = Assert.Single(Verbs.At(w, P).Pack, v => v.Activity is PutDownGear { Gear: "flint_knife", Into: not null });
        Assert.Equal(("Put flint knife in the rock cleft", (Activity)new PutDownGear(P, "flint_knife", id)), (put.Label, put.Activity));
        Assert.Equal(StepOutcome.Finished, Sim.Step(w, put.Activity, 1).Outcome);
        Assert.Equal([knife], w.Caches[id].Contents.Gear);
        Assert.DoesNotContain(knife, pack.Gear);
        var take = Verbs.At(w, P).LocationFeatures.Single(f => f.LocationFeature.Kind == LocationFeatureKind.Cache).Menu.Single(v => v.Activity is PickUpGear);
        Assert.Equal(("Take flint knife", (Activity)new PickUpGear(P, "flint_knife", id)), (take.Label, take.Activity));
        AssertEveryVerbIsTrue(w, P);
        Assert.Equal(StepOutcome.Finished, Sim.Step(w, take.Activity, 1).Outcome);
        Assert.Contains(knife, pack.Gear);
        Assert.Empty(w.Caches[id].Contents.Gear);
        Assert.Equal("no flint knife in the rock cleft", Sim.Refusal(w, take.Activity)?.Reason);
    }

    /// A full waterskin goes into a cache with its water, and the cache must have room for both.
    [Fact]
    public void AFullWaterskin_GoesInACache_OnlyWithRoomForItsWater()
    {
        var w = Camp(out _);
        var pack = Items.Pack(w, P);
        pack.Gear.RemoveAll(g => Items.Def(g).WaterLiters > 0);
        pack.Gear.Add(Items.Make("waterskin"));
        Items.Take(pack, Resource.Water, Items.Have(pack, Resource.Water));
        Items.Add(pack, Resource.Water, 4);
        var id = Caches.Place(w, w.Agent(P).Tile, CacheKind.RockCleft);
        var cleft = w.Caches[id].Contents;
        TestKit.Give(cleft, Resource.Stone, Caches.RoomKg(w.Caches[id]) - 1);
        var put = new PutDownGear(P, "waterskin", id);
        Assert.Equal("no room in the rock cleft for waterskin", Sim.Refusal(w, put)?.Reason);
        Items.Take(pack, Resource.Water, 3.5);
        Assert.Equal(StepOutcome.Finished, Sim.Step(w, put, 1).Outcome);
        Assert.Equal(0.5, Items.Have(cleft, Resource.Water), 9);
        Assert.True(Caches.RoomKg(w.Caches[id]) >= 0);
    }

    /// Every camp recipe is offered to build, refused with what it lacks (no hidden recipes), as the rest are.
    [Fact]
    public void EveryStructure_IsOfferedToBuild()
    {
        var w = Camp(out _);
        Sim.Step(w, new Wait(P), 1);
        var builds = Verbs.At(w, P).Make.Where(v => v.Activity is Make m && Recipes.Get(m.Recipe).Result.Placed).ToList();
        Assert.Equal(Recipes.All.Where(r => r.Result.Placed).Select(r => r.Id), builds.Select(v => ((Make)v.Activity).Recipe));
        Assert.Equal("Build a lean-to", builds.Single(v => v.Activity == new Make(P, "lean_to")).Label);
        Assert.Equal("there is already a shelter here (Overhang)", builds.Single(v => v.Activity == new Make(P, "tent")).Refused?.Reason); // the camp's overhang
        AssertEveryVerbIsTrue(w, P);
    }

    /// A tent in the pack can be pitched from the list, and the pitched tent packed again.
    [Fact]
    public void ATentInThePack_IsPitchedFromTheList()
    {
        var w = Camp(out var camp);
        var m = Map.Of(w);
        var open = Enumerable.Range(1, 30).Select(r => new TileId(camp.X + r, camp.Y)).First(t => m.TerrainAt(t).IsPassable() && Shelters.At(w, t) == null);
        w.Agent(P).Tile = open;
        Items.Pack(w, P).Gear.Add(Items.Make("hide_tent"));
        Sim.Step(w, new Wait(P), 1);
        var pitch = Verbs.At(w, P).Make.Single(v => v.Activity == new Make(P, "tent"));
        Assert.Equal("Pitch the tent", pitch.Label);
        Assert.True(pitch.Allowed, pitch.Refused?.Reason);
        AssertEveryVerbIsTrue(w, P);
    }

    // ---- crossing risk ----

    /// A walk onto hazardous ground is the one walk that way, with no careful pace beside it, and shows the injury
    /// odds the crossing will roll, once, on the tile walked onto.
    [Fact]
    public void AWalkOverHazardousGround_IsTheOnlyWalkThatWay_AndShowsTheRiskItRolls()
    {
        var w = Camp(out var camp);
        var m = Map.Of(w);
        var start = Enumerable.Range(1, m.Height - 2).SelectMany(y => Enumerable.Range(1, m.Width - 2).Select(x => new TileId(x, y)))
            .First(t => m.TerrainAt(t).IsPassable() && Directions.Any(d => m.TerrainAt(Map.Step(t, d)).IsPassable() && TestKit.IsTreacherous(w, Map.Step(t, d))));
        w.Agent(P).Tile = start;
        Sim.Step(w, new Wait(P), 1);
        var dir = Directions.First(d => m.TerrainAt(Map.Step(start, d)).IsPassable() && TestKit.IsTreacherous(w, Map.Step(start, d)));
        var walk = Assert.Single(Verbs.At(w, P).Walk, v => ((Travel)v.Activity).Dir == dir);
        Assert.True(walk.Risk!.TotalPct > 0);

        Sim.Step(w, walk.Activity, 1);
        Assert.Equal(walk.Risk.TotalPct, w.Agent(P).Crossing!.RiskPct);
    }

    /// A thing on a tile is called the same whoever looks: NameOf, which needs no one standing there,
    /// gives every name Verbs.At lists for the person who is.
    [Fact]
    public void NameOf_GivesTheNamesVerbsAtLists()
    {
        var w = Camp(out var camp);
        Agents.SpawnGroup(w, Species.Wolf, camp, 2);
        Npc.Spawn(w, camp);
        var pit = new FireState { Tile = camp, Pit = PitType.Open };
        Fire.AddFuel(pit, Resource.Stick, 1);
        Fire.IgniteAll(pit);
        w.Fires[new FireId(w.NextFireId++)] = pit;

        var listed = Verbs.At(w, P).LocationFeatures;
        Assert.Contains(listed, t => t.LocationFeature.Kind == LocationFeatureKind.Fire);
        Assert.Contains(listed, t => t.LocationFeature.Kind == LocationFeatureKind.Shelter);
        Assert.True(listed.Count(t => t.LocationFeature.Kind == LocationFeatureKind.Agent) == 2, "the wolves and the NPC");
        foreach (var t in listed) Assert.Equal(t.Name, Verbs.NameOf(w, t.LocationFeature));
    }
}
