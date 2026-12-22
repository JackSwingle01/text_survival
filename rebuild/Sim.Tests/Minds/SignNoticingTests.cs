using CsCheck;

namespace Survival.Tests;

/// Signs are noticed, not handed over (#606; spec 2026-12-03 "What the player reads", "Noticing" and "Memory"): every sign
/// on a tile in view passes through the one noticing model, by how plain it is against how far the watcher sees, and a
/// person's memory holds each noticed sign as read until the tile is seen again.
public class SignNoticingTests
{
    static readonly TileId Centre = NoticingTests.Centre;
    static TileId East(int tiles) => NoticingTests.East(tiles);

    /// Light snow at -10 C, calm: fresh snow falls on everything.
    static readonly WeatherSample Snowing = new(0, WeatherCondition.LightSnow, -10, 0, 0.6, 0.9, WindDirection.North);

    static Sign SignOf(World w, TileId t, SignKind kind) => Signs.At(w, t).Single(s => s.Kind == kind);

    static IReadOnlyList<SeenSign> Held(Agent person, TileId t) => Memory.Of(person).Places.GetValueOrDefault(t)?.Signs ?? [];

    static void Walk(World w, TileId into, Species maker, int count)
    {
        for (int i = 0; i < count; i++) Tracks.RecordMove(w, Map.Step(into, Direction.South), into, maker, Tracks.IndividualDepth(maker));
    }

    static void Forage(World w, Agent person)
    {
        w.PoolCache![person.Tile] = [new ForagePool("Ground", 0.5, [])];
        person.Doing = new Doing { Plain = new Gather(person.Id, 0), MinutesLeft = 60 };
    }

    [Fact]
    public void ACarcassInPlainView_ByDay_IsNoticed_AndHeld()
    {
        var w = NoticingTests.Plain();
        var me = NoticingTests.Person(w, Centre);
        Carcasses.Create(w, East(4), "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("test")), w.Minute);
        Assert.True(Noticing.Of(w, me).Notices(SignOf(w, East(4), SignKind.Carcass)));
        Memories.Glance(w, me);
        Assert.Contains(Held(me, East(4)), s => s.Kind == SignKind.Carcass && s.Name == "Caribou");
    }

    /// A carcass snowed under is hidden; a thaw that bares the ground shows it again, however much snow fell on it since.
    [Fact]
    public void ACarcassSnowedUnder_IsHidden_AndShowsAgainOnceTheGroundIsBare()
    {
        var w = NoticingTests.Plain(Snowing with { Rolled = WeatherCondition.HeavySnow });
        var me = NoticingTests.Person(w, Centre);
        Carcasses.Create(w, East(1), "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("test")), w.Minute);
        while (Ground.Underfoot(w, East(1)).SnowDepthM < 1) w.Minute += 6 * 60;
        Assert.False(Noticing.Of(w, me).Notices(SignOf(w, East(1), SignKind.Carcass)));

        var (minute, byClass) = w.SurfaceCache!.Value;
        w.SurfaceCache = (minute, byClass.ToDictionary(c => c.Key, c => c.Value with { SnowDepthM = 0 }));
        Assert.True(Noticing.Of(w, me).Notices(SignOf(w, East(1), SignKind.Carcass)));
    }

    /// A hare's prints, a night and a day of light snow old, read at 21:00: not made out underfoot, nor from the next
    /// tile. The same prints fresh, by day, under a clear sky, are.
    [Fact]
    public void FaintOldPrints_UnderFreshSnow_AtNight_AreNotNoticed()
    {
        var w = NoticingTests.Plain(Snowing);
        var me = NoticingTests.Person(w, Centre);
        Walk(w, Centre, Species.Hare, 1);
        Walk(w, East(1), Species.Hare, 1);
        w.Minute = 36 * 60;
        Assert.True(Weather.IsDarkOut(w, w.Minute));
        var noticing = Noticing.Of(w, me);
        Assert.DoesNotContain(Signs.At(w, Centre).Concat(Signs.At(w, East(1))), s => s.Kind == SignKind.Prints && noticing.Notices(s));

        var fresh = NoticingTests.Plain();
        var you = NoticingTests.Person(fresh, Centre);
        Walk(fresh, Centre, Species.Hare, 1);
        Walk(fresh, East(1), Species.Hare, 1);
        Assert.True(Noticing.Of(fresh, you).Notices(SignOf(fresh, Centre, SignKind.Prints)));
        Assert.True(Noticing.Of(fresh, you).Notices(SignOf(fresh, East(1), SignKind.Prints)));
    }

    /// A person's prints days old under a clear sky, so worn they are missed standing on them; searching the tile's ground
    /// (foraging) makes them out.
    [Fact]
    public void SearchingATile_MakesAFaintSignThereNoticed()
    {
        var w = NoticingTests.Plain();
        var me = NoticingTests.Person(w, Centre);
        Walk(w, Centre, Species.Human, 1);
        while (Tracks.Read(w, Centre).Single().FreshnessPct > 0.17) w.Minute += 60;
        var prints = SignOf(w, Centre, SignKind.Prints);
        Assert.False(Noticing.Of(w, me).Notices(prints));
        Forage(w, me);
        Assert.True(Work.Searches(w, me));
        Assert.True(Noticing.Of(w, me).Notices(prints));
    }

    /// Property (spec, "Checks by risk"): more prints (a plainer sign) or searching never lose a sign that was noticed;
    /// fresh snow and the dark never make out one that was missed. Within reach is certain, so the chance is 0 or 1.
    [Fact]
    public void APlainerSign_OrMoreAttention_NeverLowersTheChance_DarkAndFreshSnowNeverRaiseIt()
    {
        var underfootOrNear = Gen.Frequency((2, Gen.Const(0)), (3, Gen.Int[1, 6])); // searching reaches only the tile underfoot
        Gen.Select(underfootOrNear, Gen.Int[1, 5], Gen.Int[0, 72], Gen.Bool).Sample(t =>
        {
            var (tiles, wolves, ageHours, night) = t;
            bool Noticed(int count, bool searching = false, bool snow = false, bool dark = false)
            {
                var w = NoticingTests.Plain(snow ? Snowing : null);
                long read = 4 * 1440 + (dark ? 15 : 3) * 60, made = read - ageHours * 60; // read at midnight or noon, the same age
                w.Minute = made;
                var me = NoticingTests.Person(w, Centre);
                Walk(w, East(tiles), Species.Wolf, count);
                w.Minute = read;
                if (searching) Forage(w, me);
                return Signs.At(w, East(tiles)).FirstOrDefault(s => s.Kind == SignKind.Prints) is { } s && Noticing.Of(w, me).Notices(s);
            }
            bool noticed = Noticed(wolves, dark: night);
            if (noticed) Assert.True(Noticed(wolves + 1, dark: night), "one more wolf's prints were missed");
            if (noticed) Assert.True(Noticed(wolves, searching: true, dark: night), "searching missed them");
            if (Noticed(wolves, snow: true, dark: night)) Assert.True(Noticed(wolves, dark: night), "made out under fresh snow, missed without it");
            if (Noticed(wolves, dark: true)) Assert.True(Noticed(wolves), "made out in the dark, missed by day");
        }, iter: 100);
    }

    /// AC: a held sign stays after its feature changes out of sight, and is replaced when the tile is seen again.
    [Fact]
    public void AHeldSign_StaysAsRead_WhileOutOfSight_AndIsReplacedWhenSeenAgain()
    {
        var w = NoticingTests.Plain();
        var me = NoticingTests.Person(w, Centre);
        Walk(w, East(1), Species.Wolf, 4);
        Memories.Glance(w, me);
        Assert.Equal(4, Held(me, East(1)).Single(s => s.Kind == SignKind.Prints).Prints!.Value.Traffic);

        me.Tile = new TileId(0, 0);
        Memories.Glance(w, me);
        Assert.False(Sight.InSight(w, me, East(1)));
        Walk(w, East(1), Species.Wolf, 6);
        Memories.Glance(w, me);
        Assert.Equal(4, Held(me, East(1)).Single(s => s.Kind == SignKind.Prints).Prints!.Value.Traffic);

        me.Tile = Centre;
        Memories.Glance(w, me);
        Assert.Equal(10, Held(me, East(1)).Single(s => s.Kind == SignKind.Prints).Prints!.Value.Traffic);
    }

    /// A look from further off keeps what was read up close: prints made out underfoot stay held when the tile is seen
    /// again from where they cannot be made out; once the weather has finished them, a look drops them.
    [Fact]
    public void ALookFromAfar_KeepsWhatWasReadUpClose_UntilTheSignIsGone()
    {
        var w = NoticingTests.Plain();
        var me = NoticingTests.Person(w, East(3));
        Walk(w, East(3), Species.Human, 1);
        Memories.Receipt(w, me, me.Tile);
        Assert.Contains(Held(me, East(3)), s => s.Kind == SignKind.Prints);

        me.Tile = Centre;
        Assert.False(Noticing.Of(w, me).Notices(SignOf(w, East(3), SignKind.Prints)));
        Memories.Glance(w, me);
        Assert.Contains(Held(me, East(3)), s => s.Kind == SignKind.Prints);

        w.Minute += 30 * 1440;
        Assert.Empty(Tracks.Read(w, East(3)));
        Memories.Glance(w, me);
        Assert.DoesNotContain(Held(me, East(3)), s => s.Kind == SignKind.Prints);
    }

    /// The Here drawer lists prints underfoot as last noticed, not as the world holds them: none before the look.
    [Fact]
    public void PrintsUnderfoot_AreListedHere_OnlyOnceNoticed()
    {
        var w = NoticingTests.Plain();
        var me = NoticingTests.Person(w, Centre);
        Walk(w, Centre, Species.Wolf, 4);
        bool Listed() => Verbs.At(w, me.Id).LocationFeatures.Any(f => f.LocationFeature.Kind == LocationFeatureKind.Track);
        Assert.False(Listed());
        Memories.Receipt(w, me, Centre);
        Assert.True(Listed());
    }

    /// A look asks each tile in view whether a sign may lie on it, where the map view gathers the whole world's sign tiles: one
    /// rule, so the two agree on every tile, fire pits aside, which a look finds from the fires.
    [Fact]
    public void MayLieOn_AgreesWithTilesWith_OnEveryTile()
    {
        var w = NoticingTests.Plain();
        Carcasses.Create(w, East(2), "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("test")), w.Minute);
        Walk(w, East(1), Species.Wolf, 4);
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = East(3) };
        NoticingTests.Person(w, East(5)).Body.DeathCause = new Cause(null, "test");
        NoticingTests.Person(w, East(7));
        w.Beddings[East(6)] = new BeddingState(BeddingKind.Camp, new Cause(null, "test"));
        var withSigns = Signs.TilesWith(w);
        var m = Map.Of(w);
        int agreed = 0;
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
            {
                var t = new TileId(x, y);
                Assert.Equal(withSigns.Contains(t), Signs.MayLieOn(w, t) || Fire.PitAt(w, t) != null);
                if (withSigns.Contains(t)) agreed++;
            }
        Assert.True(agreed >= 6, $"only {agreed} tiles with signs: the scene lost a kind");
    }

    /// AC: noticing adds no field to any location feature's state: the world saves the same after every sign on the map has
    /// been asked about.
    [Fact]
    public void Noticing_ChangesNothingInTheWorld()
    {
        var w = NoticingTests.Plain();
        var me = NoticingTests.Person(w, Centre);
        Carcasses.Create(w, East(2), "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("test")), w.Minute);
        Walk(w, East(1), Species.Wolf, 4);
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = East(3) };
        var before = Save.ToJson(w);
        var noticing = Noticing.Of(w, me);
        foreach (var t in Signs.TilesWith(w))
            foreach (var s in Signs.At(w, t)) _ = noticing.Notices(s);
        Assert.Equal(before, Save.ToJson(w));
    }
}
