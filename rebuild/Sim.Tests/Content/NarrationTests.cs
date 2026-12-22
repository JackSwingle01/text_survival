using static TestKit;

namespace Survival.Tests;

/// Narration: the player's words for what happens, shared by the CLI and the web host. Second person,
/// present tense, short; only what the player could know of.
public class NarrationTests
{
    static readonly AgentId P = AgentId.Player;

    [Fact]
    public void ThePlayersOwnDoings_ReadInTheSecondPersonPresent()
    {
        var w = Camp(out var camp);
        Assert.Equal("You light a fire.", Narration.ForPlayer(w, new FireLit(0, new FireId(0), camp, P))!.Text);
        // A discrete resource by its count, a continuous one by its amount (#142).
        Assert.Equal("You add 2 birch branches to the fire.", Narration.ForPlayer(w, new FuelAdded(0, new FireId(0), camp, P, Resource.BirchBranch, 4, 2))!.Text);
        Assert.Equal("You eat 0.5 kg berries.", Narration.ForPlayer(w, new Ate(0, P, camp, Resource.Berries, 0.5, 250))!.Text);
        Assert.Equal("You eat 120 g berries.", Narration.ForPlayer(w, new Ate(0, P, camp, Resource.Berries, 0.12, 60))!.Text);
        Assert.Equal("You are shivering.", Narration.ForPlayer(w, new EffectStarted(0, P, camp, EffectKind.Shivering))!.Text);
        Assert.Equal("You are no longer wet.", Narration.ForPlayer(w, new EffectEnded(0, P, camp, EffectKind.Wet))!.Text);
        Assert.Equal(("You are thirsty.", Tone.Bad), Narration.ForPlayer(w, new DeprivationStarted(0, P, camp, Deprivation.Thirsty)) is { } t ? (t.Text, t.Tone) : default);
        Assert.Equal(("You are no longer tired.", Tone.Good), Narration.ForPlayer(w, new DeprivationEnded(0, P, camp, Deprivation.Tired)) is { } r ? (r.Text, r.Tone) : default);
        Assert.Equal("The fire goes out.", Narration.ForPlayer(w, new FireDied(0, new FireId(0), camp))!.Text);
        Assert.Equal(Tone.Bad, Narration.ForPlayer(w, new FireDied(0, new FireId(0), camp))!.Tone);
    }

    /// Another's private business, or a fire out of reach, is not the player's to hear.
    [Fact]
    public void WhatThePlayerCannotKnow_IsNotNarrated()
    {
        var w = Camp(out var camp);
        var npc = Npc.Spawn(w, camp);
        var far = new TileId(camp.X + 5, camp.Y);
        Assert.Null(Narration.ForPlayer(w, new Ate(0, npc, camp, Resource.Berries, 0.5, 250)));
        Assert.Null(Narration.ForPlayer(w, new FireDied(0, new FireId(0), far)));
        Assert.Null(Narration.ForPlayer(w, new PlanRefused(0, npc, camp, "Eat", "no food")));
        // Told at camp (a receipt), another's doing reads in the third person.
        Assert.Equal($"{Names.Person(w, npc)} lights a fire.", Narration.Of(w, new FireLit(0, new FireId(0), camp, npc))!.Text);
    }

    /// Every event a real day at camp and on the trail produces for the player is narrated, and every
    /// line is a sentence: a capital, a full stop, no code keys.
    [Fact]
    public void EveryLineOfARealDay_IsASentence()
    {
        var w = Camp(out var camp);
        TestKit.Supply(w);
        TestKit.Give(Items.Pack(w, P), Resource.Berries, 1);
        var events = new List<WorldEvent>();
        var light = Verbs.At(w, P).Tile.Single(v => v.Activity is StartFire);
        for (int i = 0; i < 20 && !(Fire.PitAt(w, camp) is FireId f && Fire.IsActive(w.Fires[f])); i++) events.AddRange(Sim.Step(w, light.Activity, 1).Events);
        events.AddRange(Sim.Step(w, new AddFuel(P, Resource.BirchBranch, 1), 1).Events);
        events.AddRange(Sim.Step(w, new Eat(P, Resource.Berries, 0.5), 10).Events);
        // TestKit.Supply packs twice what the body can carry: set most of it down to make room for finds and to walk (speed is at zero under it).
        foreach (var r in new[] { Resource.Stick, Resource.BirchBranch, Resource.PineBranch, Resource.Bone }) Items.Move(Items.Pack(w, P), new Inventory(), r, 100);
        // A search at camp can come up empty, so search until something turns up.
        for (int i = 0; i < 6 && !events.OfType<Gathered>().Any(g => g.What.Length > 0); i++) events.AddRange(Sim.Step(w, new Gather(P, 0), 60).Events);
        var walk = Verbs.At(w, P).Walk.First(v => v.Allowed);
        events.AddRange(Sim.Step(w, walk.Activity, walk.Minutes).Events);
        var lines = events.Select(e => Narration.ForPlayer(w, e)).OfType<Narrated>().ToList();
        Assert.DoesNotContain(lines, l => l.Text.StartsWith("You reach ", StringComparison.Ordinal)); // a step onto ordinary ground is not told (#769)
        Assert.Contains(lines, l => l.Text.StartsWith("You gather ", StringComparison.Ordinal));
        Assert.All(lines, l => Assert.Matches(@"^[A-Z].*[.!]$", l.Text));
        Assert.All(lines, l => Assert.DoesNotMatch("[a-z][A-Z]", l.Text));
    }

    /// The map shows where the player is: a step is not told, and a named place only the first time they reach it (#769).
    [Fact]
    public void Walking_IsToldOnlyOnTheFirstArrivalAtANamedPlace()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var (site, beside, dir) = (from x in Enumerable.Range(1, m.Width - 2)
                                   from y in Enumerable.Range(1, m.Height - 2)
                                   let t = new TileId(x, y)
                                   where m.SiteAt(t) != null && t != m.Camp && m.CaveAt(t) == Cave.None
                                   from d in new[] { Direction.North, Direction.South, Direction.East, Direction.West }
                                   let n = Map.Step(t, Opposite(d))
                                   where m.SiteAt(n) == null && n != m.Camp && m.CaveAt(n) == Cave.None && m.TerrainAt(n) == Terrain.Plain
                                   select (t, n, d)).First();
        w.Agent(P).Tile = beside;
        List<Narrated> Walk(Direction d) =>
            [.. Sim.Step(w, new Travel(P, d), 600).Events.OfType<Moved>().Select(e => Narration.ForPlayer(w, e)).OfType<Narrated>()];

        Assert.Equal($"You reach {Narration.Place(w, site)}.", Assert.Single(Walk(dir)).Text);
        Assert.Equal(site, w.Agent(P).Tile);
        Assert.Empty(Walk(Opposite(dir)));
        Assert.Equal(beside, w.Agent(P).Tile);
        Assert.Empty(Walk(dir));
    }

    static Direction Opposite(Direction d) => d switch
    {
        Direction.North => Direction.South,
        Direction.South => Direction.North,
        Direction.East => Direction.West,
        _ => Direction.East,
    };

    [Fact]
    public void AReceiptsChanges_ReadInWords()
    {
        Assert.Equal("The fire was roaring. Now it is embers.", Narration.Change(new Change(ChangeKind.Fire, "fire", "Roaring", "Embers")));
        Assert.Equal("The birch bark in the pile is gone.", Narration.Change(new Change(ChangeKind.Pile, "BirchBark", "1.0", null)));
        Assert.Equal("The pile's birch bark: 1.0 kg, now 2.5 kg.", Narration.Change(new Change(ChangeKind.Pile, "BirchBark", "1.0", "2.5")));
        Assert.Equal("1.0 kg birch bark in the pile.", Narration.Change(new Change(ChangeKind.Pile, "BirchBark", null, "1.0")));
        Assert.Equal("The pile's water: 1 L, now 2.5 L.", Narration.Change(new Change(ChangeKind.Pile, "Water", "1.0", "2.5")));
        Assert.Equal("1 L water in the pile.", Narration.Change(new Change(ChangeKind.Pile, "Water", null, "1.0")));
        var sign = new TrackSign(Species.Wolf, 0.9, 3, TrafficPattern.Heading, Direction.North, 60, 0.02, 3, 0);
        Assert.Equal("heading north, fresh", Narration.Reading(sign));
    }

    /// Water reads in litres wherever an amount of it is worded: gathered, put down, taken, waiting at the fire (#290).
    [Fact]
    public void WaterLines_ReadInLitres()
    {
        var w = TestWorlds.Bare(17);
        var camp = Map.Of(w).Camp;
        var got = new Inventory();
        Items.Add(got, Resource.Water, 0.25);
        Assert.Equal("You gather 0.25 L water.", Narration.ForPlayer(w, new Gathered(0, P, camp, Items.Describe(got)))!.Text);
        Assert.Equal("You put down 1 L water.", Narration.ForPlayer(w, new PutOnPile(0, P, camp, Resource.Water, 1, 0))!.Text);
        Assert.Equal("You pick up 0.5 L water.", Narration.ForPlayer(w, new PickedUp(0, P, camp, Resource.Water, 0.5, false))!.Text);
    }

    /// A kill an animal makes on the player's tile is told while they are awake; asleep or elsewhere it is not (#611).
    [Fact]
    public void AKillOnThePlayersTile_IsToldOnlyWhileTheyWatch()
    {
        var w = Camp(out var camp);
        var wolf = Agents.Spawn(w, Species.Wolf, camp);
        var kill = new Killed(0, AgentId.Player, Species.Caribou, 100, camp, wolf);
        Assert.Equal("A wolf brings down a caribou.", Narration.ForPlayer(w, kill)!.Text);
        Assert.Null(Narration.ForPlayer(w, kill with { Tile = new TileId(camp.X + 5, camp.Y) }));
        Effects.Set(w.Agent(P).Body, EffectKind.Asleep, 40 / 90.0);
        Assert.Null(Narration.ForPlayer(w, kill));
    }
    /// What another person does on the player's tile is told as it happens, in the third person; on another tile it is not (#677).
    [Fact]
    public void AnothersTakingFromThePileWhereYouStand_IsToldLive_AndNotFromAnotherTile()
    {
        var (w, _, npc) = CampWithACompanion();
        var heard = Narration.Heard(w, Sim.Step(w, new Wait(P), 5).Events);
        Assert.Contains($"{Names.Person(w, npc)} picks up 10 sticks.", heard.Select(l => l.Text)); // its own camp's pile: not taken

        var (w2, camp2, npc2) = CampWithACompanion(playerAt: c => Neighbour(c));
        var events = Sim.Step(w2, new Wait(P), 5).Events;
        Assert.Contains(events, e => e is PickedUp { Tile: var t } u && t == camp2 && u.Who == npc2);
        Assert.DoesNotContain(Narration.Heard(w2, events), l => l.Event is PickedUp);
    }

    /// The live lines and the receipt split the time between them: what was seen is not in the receipt on
    /// coming back, and what happened while away is told only by the receipt.
    [Fact]
    public void WhatIsToldLive_IsNotToldAgainInTheReceipt_AndTheTimeAwayIsToldOnlyThere()
    {
        var (w, camp, npc) = CampWithACompanion();
        TestKit.Give(Items.PileAt(w, camp), Resource.PineFirewood, 2); // picked up once the sticks are alight
        var live = new List<PickedUp>();
        for (int i = 0; i < 10 && live.Count == 0; i++)
            live.AddRange(Narration.Heard(w, Sim.Step(w, new Wait(P), 1).Events).Select(l => l.Event).OfType<PickedUp>());
        var seen = Assert.Single(live);
        w.Agent(P).Tile = Neighbour(camp);
        var away = Sim.Step(w, new Wait(P), 5).Events;
        Assert.Contains(away, e => e is PickedUp u && u.Who == npc);
        Assert.DoesNotContain(Narration.Heard(w, away), l => l.Event is PickedUp);
        w.Agent(P).Tile = camp;
        var back = Sim.Step(w, new Wait(P), 1).Events;
        Assert.DoesNotContain(Narration.Heard(w, back), l => l.Event is PickedUp);
        var told = Assert.Single(back.OfType<Noticed>()).Receipt.Happened.OfType<PickedUp>().ToList();
        Assert.NotEmpty(told);
        Assert.All(told, u => Assert.True(u.Minute > seen.Minute, $"{u} was seen, and is in the receipt too"));
    }

    /// Asleep the player hears nothing of it as it happens: the morning's receipt tells it.
    [Fact]
    public void AnothersDoingWhileYouSleep_IsToldOnlyByTheMorning()
    {
        var (w, _, npc) = CampWithACompanion();
        w.Agent(P).Body.SleepDebtMinutes = 48 * 60;
        var night = Sim.Step(w, new Sleep(P), 5).Events;
        Assert.Contains(night, e => e is PickedUp u && u.Who == npc);
        Assert.DoesNotContain(Narration.Heard(w, night), l => l.Event is PickedUp);
        Effects.Set(w.Agent(P).Body, EffectKind.Asleep, 0);
        var morning = Assert.Single(Sim.Step(w, new Wait(P), 1).Events.OfType<Noticed>()).Receipt;
        Assert.Contains(morning.Happened, e => e is PickedUp u && u.Who == npc);
    }

    /// Repeats of one act a few minutes apart are told once, with what they came to.
    [Fact]
    public void RepeatsOfOneAct_AreToldOnce_WithTheirSum()
    {
        var w = Camp(out var camp);
        var npc = Npc.Spawn(w, camp);
        var take = new PickedUp(10, npc, camp, Resource.Tinder, 0.144, true);
        var seen = new Witnessed(13, P, camp, [take, take with { Minute = 11 }, take with { Minute = 12 }, take with { Minute = 13 }]);
        var line = Assert.Single(Narration.Heard(w, [seen]));
        Assert.Equal($"{Names.Person(w, npc)} takes {Names.Amount(Resource.Tinder, 0.576, 0)} from the pile.", line.Text);
        // A different thing, or the same long after, is its own line.
        Assert.Equal(3, Narration.Merged([take, take with { Resource = Resource.Stick }, take with { Minute = 10 + Narration.MergeMinutes + 1 }]).Count);
    }

    /// Another's washing and pitching read in the third person.
    [Fact]
    public void AnothersWashingAndPitching_ReadInTheThirdPerson()
    {
        var w = Camp(out var camp);
        var npc = Npc.Spawn(w, camp);
        Assert.Equal($"{Names.Person(w, npc)} washes with snow, and is left damp.", Narration.Of(w, new Washed(0, npc, camp, WashedIn.Snow))!.Text);
        var tent = Recipes.All.First(r => r.Requires.Contains(Requirement.Tent));
        Assert.StartsWith($"{Names.Person(w, npc)} pitches the ", Narration.Of(w, new Built(0, npc, camp, tent.Id, []))!.Text);
    }

    /// The camp with sticks and tinder in its pile, the player having taken it in, and a chilled companion who
    /// takes the sticks the next minute and the tinder the one after (seed 17's bare world).
    static (World W, TileId Camp, AgentId Npc) CampWithACompanion(Func<TileId, TileId>? playerAt = null)
    {
        var w = Camp(out var camp);
        TestKit.Give(Items.PileAt(w, camp), Resource.Tinder, 1);
        TestKit.Give(Items.PileAt(w, camp), Resource.Stick, 3);
        w.Agent(P).Tile = playerAt?.Invoke(camp) ?? camp;
        Sim.Step(w, new Wait(P), 1);
        var npc = Npc.Spawn(w, camp, camp: camp);
        w.Agent(npc).Body.CoreTempF = 97.0; // chilled: it makes its fire from the pile now, not later
        return (w, camp, npc);
    }

    static TileId Neighbour(TileId t) => new(t.X, t.Y + 1);
}
