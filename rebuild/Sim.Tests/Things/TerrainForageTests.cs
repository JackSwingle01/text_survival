namespace Survival.Tests;

/// Every terrain's and cave's forage base density is 1: its table alone says what it grows, and the tile
/// spread around the base is the same share on every terrain.
public class TerrainForageTests
{
    static IReadOnlyDictionary<Resource, double> FirstHour(ForagePool pool) =>
        new Dictionary<Resource, double>(Pools.ExpectedForageByMinute(pool, pool.Density).Skip(59).First());

    [Fact]
    public void PlainTile_AtItsBaseDensity_ForecastsTheOpenTableAtDensityOne()
    {
        var plain = Terrain.Plain.Row().Forage!;
        var open = Content.Tables.Forage["Open"];
        Assert.Equal("Open", plain.Table);
        var atBase = FirstHour(new ForagePool("forage", plain.Density, open));
        var atOne = FirstHour(new ForagePool("forage", 1.0, open));
        Assert.Equal(atOne.Keys, atBase.Keys);
        foreach (var (r, kg) in atOne) Assert.Equal(kg, atBase[r], 12);
    }

    [Fact]
    public void EveryTerrainAndCave_HasBaseDensityOne()
    {
        var bases = Enum.GetValues<Terrain>().Where(t => t.Row().Forage != null).Select(t => (t.ToString(), t.Row().Forage!.Density))
            .Concat(new[] { Cave.Entrance, Cave.Floor }.Select(c => ($"Cave{c}", c.Row().Forage.Density)));
        Assert.All(bases, b => Assert.Equal(1.0, b.Density));
    }
}
