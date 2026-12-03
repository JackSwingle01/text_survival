using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Survival;
using Xunit;

namespace Survival.Tests;

/// The ground's interface: one read gives the surface, and every effect is worked out from the surface
/// alone. The oracle is the column's own effects, recorded before they were worked out from the surface.
public class SurfaceTests
{
    /// label | traversal | hazard | search(0, 0.3) | search(0.02, 0.05) | walking wet 0 | walking wet 0.05 | resting 0.2 |
    /// working 0 | snow depth | water depth | drinkable | iced | layer count
    static readonly string[] Recorded =
    [
        "loam-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "loam-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.0852404596808658|0|0|False|4",
        "loam-slush|4.894971473304632|0.05|0.09999999999999998|0.09999999999999998|0.029280189040773272|0.029280189040773272|0.89617514954535|0|0|False|4",
        "loam-thaw|1.5742933133727852|0.05|0.13591430824116302|0.09999999999999998|0.03962182658188219|0.03962182658188219|0.2880285639196123|0|0|False|2",
        "loam-crust|1.4797788821933735|0.15000000000000002|0.20116478269707427|0.09999999999999998|0.002316890429568276|0.002316890429568276|0.2662784057676419|0|0|False|2",
        "loam-rain|1.8791040811292765|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.25370059366854164|0.12098600789011259|0.12098600789011259|False|3",
        "loam-wet|1.854754858415421|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.25329940089675074|0.11506903223490876|0.11506903223490876|False|3",
        "loam-dry|1.1405775266192149|0.05|0.7356896586144673|0.09999999999999998|0.06293851696065159|0.06293851696065159|0.05918679795635352|0.028916649172157367|0.028916649172157367|False|3",
        "loam-frozen|1.058848046096606|0.15000000000000002|0.8092296241666856|0.2153777450001142|0.0036918885278220594|0.0036918885278220594|0.05866624077848997|0.004923884499281467|0|True|3",
        "forestFloor-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "forestFloor-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.0852404596808658|0|0|False|4",
        "forestFloor-slush|4.894971473304632|0.05|0.09999999999999998|0.09999999999999998|0.029280189040773272|0.029280189040773272|0.89617514954535|0|0|False|4",
        "forestFloor-thaw|1.5742933133727852|0.05|0.13591430824116302|0.09999999999999998|0.039177269673918734|0.039177269673918734|0.2880285639196123|0|0|False|2",
        "forestFloor-crust|1.4797788821933735|0.15000000000000002|0.20116478269707427|0.09999999999999998|0.002399451512439875|0.002399451512439875|0.2662784057676419|0|0|False|2",
        "forestFloor-rain|1.9142560985924362|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.25370059366854164|0.13037655793618047|0.13037655793618047|False|3",
        "forestFloor-wet|1.8933458855482541|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.25329940089675074|0.1253905113219569|0.1253905113219569|False|3",
        "forestFloor-dry|1.179089448704338|0.05|0.6941668045711139|0.09999999999999998|0.07380283367107729|0.07380283367107729|0.05918679795635352|0.04275760051994184|0.04275760051994184|False|3",
        "forestFloor-frozen|1.058848046096606|0.15000000000000002|0.7851905676692513|0.09999999999999998|0.009231207347512468|0.009231207347512468|0.05866624077848997|0.012936903331759602|0.007043067615485819|False|3",
        "slope-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "slope-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.0852404596808658|0|0|False|4",
        "slope-slush|4.894971473304632|0.05|0.09999999999999998|0.09999999999999998|0.029280189040773272|0.029280189040773272|0.89617514954535|0|0|False|4",
        "slope-thaw|1.5742933133727852|0.05|0.13591430824116302|0.09999999999999998|0.038885235847919024|0.038885235847919024|0.2880285639196123|0|0|False|2",
        "slope-crust|1.4797788821933735|0.15000000000000002|0.20116478269707427|0.09999999999999998|0.0010088998288749708|0.0010088998288749708|0.2662784057676419|0|0|False|2",
        "slope-rain|1.484589417168829|0.15000000000000002|0.19211348748664903|0.09999999999999998|0.05243205231312502|0.05243205231312502|0.25370059366854164|0.01559491050257535|0.01559491050257535|False|3",
        "slope-wet|1.4245227078025757|0.15000000000000002|0.21714090652457496|0.09999999999999998|0.04607902812044417|0.04607902812044417|0.25329940089675074|0.0076536302617242966|0.0076536302617242966|False|3",
        "slope-dry|1.0601180472165055|0.05|0.8224396061309395|0.2946376367856366|0.038821985197016295|0.038821985197016295|0.05918679795635352|0|0|False|2",
        "slope-frozen|1.058848046096606|0.15000000000000002|0.82400127766453|0.30400766598718054|0.0013028730838659545|0.0013028730838659545|0.05866624077848997|0|0|False|2",
        "rock-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "rock-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.0852404596808658|0|0|False|4",
        "rock-slush|4.894971473304632|0.05|0.09999999999999998|0.09999999999999998|0.029280189040773272|0.029280189040773272|0.89617514954535|0|0|False|4",
        "rock-thaw|1.5742933133727852|0.05|0.13281368734828314|0.09999999999999998|0.04201083223810131|0.04201083223810131|0.2880285639196123|0.0010335402976266357|0.0010335402976266357|False|3",
        "rock-crust|1.4797788821933735|0.15000000000000002|0.20116478269707427|0.09999999999999998|0|0|0.2662784057676419|0|0|False|2",
        "rock-rain|1.4741644018129614|0.15000000000000002|0.2004683389713101|0.09999999999999998|0.05002357842050679|0.05002357842050679|0.25370059366854164|0.012809960007688326|0.012809960007688326|False|3",
        "rock-wet|1.4245227078025757|0.15000000000000002|0.22198664293727022|0.09999999999999998|0.044606318247016795|0.044606318247016795|0.25329940089675074|0.006038384790825834|0.006038384790825834|False|3",
        "rock-dry|1.0601180472165055|0.05|0.8177601478557267|0.2665608871343602|0.041023465954412856|0.041023465954412856|0.05918679795635352|0.0015598194250709125|0.0015598194250709125|False|3",
        "rock-frozen|1.058848046096606|0.15000000000000002|0.82400127766453|0.30400766598718054|0|0|0.05866624077848997|0|0|False|2",
        "peat-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "peat-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.0852404596808658|0|0|False|4",
        "peat-slush|4.894971473304632|0.05|0.09999999999999998|0.09999999999999998|0.029280189040773272|0.029280189040773272|0.89617514954535|0|0|False|4",
        "peat-thaw|1.7630919924078976|0.05|0.09999999999999998|0.09999999999999998|0.07345344076042304|0.07345344076042304|0.2880285639196123|0.04569180095052881|0.04569180095052881|False|3",
        "peat-crust|1.6057163448264218|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.026840185437473317|0.026840185437473317|0.2662784057676419|0.04058426069044177|0.03242523179684165|False|3",
        "peat-rain|2.3673421719690606|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.25370059366854164|0.2595735173462495|0.25141448845264935|False|3",
        "peat-wet|2.358910120183763|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.25329940089675074|0.2580684211183049|0.2499093922247048|False|3",
        "peat-dry|1.8145085455025165|0.05|0.09999999999999998|0.09999999999999998|0.12|0.12|0.05918679795635352|0.27928240105167307|0.2711233721580729|False|3",
        "peat-frozen|1.7451476018792649|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.05866624077848997|0.26100060344466447|0.24694773883479057|False|3",
        "iceSheet-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "iceSheet-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.0852404596808658|0|0|False|4",
        "iceSheet-slush|4.894971473304632|0.05|0.09999999999999998|0.09999999999999998|0.029280189040773272|0.029280189040773272|0.89617514954535|0|0|False|4",
        "iceSheet-thaw|1.5742933133727852|0.05|0.13591430824116302|0.09999999999999998|0.036|0.036|0.2880285639196123|0|0|False|2",
        "iceSheet-crust|1.4797788821933735|0.15000000000000002|0.20116478269707427|0.09999999999999998|0|0|0.2662784057676419|0|0|False|2",
        "iceSheet-rain|1.4262123717738706|0.15000000000000002|0.23889821899437502|0.09999999999999998|0.036|0.036|0.25370059366854164|0|0|False|2",
        "iceSheet-wet|1.4245227078025757|0.15000000000000002|0.2401017973097478|0.09999999999999998|0.036|0.036|0.25329940089675074|0|0|False|2",
        "iceSheet-dry|1.0601180472165055|0.05|0.8224396061309395|0.2946376367856366|0.036|0.036|0.05918679795635352|0|0|False|2",
        "iceSheet-frozen|1.058848046096606|0.15000000000000002|0.82400127766453|0.30400766598718054|0|0|0.05866624077848997|0|0|False|2",
        "pond-under-snow-0|1.1368265288633406|0|0.8197253397351807|0.27835203841108425|0.03342809562307809|0.03342809562307809|0.025805590142758822|0.03428596327884761|0.03428596327884761|False|4",
        "pond-under-packed-snow-0|1.3624561002121844|0.04999437500000001|0.8569693062428486|0.5018158374570918|0.03342809562307809|0.03342809562307809|0.013390934640202853|0.03428596327884761|0.03428596327884761|False|4",
        "pond-under-snow-60|1.070401584579025|0.35|0.7452126701792052|0.09999999999999998|0.005955124004611429|0.005955124004611429|0.03772663059701889|0.047202479343246014|0|True|5",
        "pond-under-packed-snow-60|1.028076221255142|0.35|0.7824566366868733|0.09999999999999998|0.005955124004611429|0.005955124004611429|0.025311975094462917|0.047202479343246014|0|True|5",
        "pond-under-snow-600|1.070401584579025|0.35|0.720585891964902|0.09999999999999998|0.005686241795484739|0.005686241795484739|0.03772663059701889|0.05541140541468041|0|True|5",
        "pond-under-packed-snow-600|1.028076221255142|0.35|0.75782985847257|0.09999999999999998|0.005686241795484739|0.005686241795484739|0.025311975094462917|0.05541140541468041|0|True|5",
        "open-water|1.8|0|0.09999999999999998|0.09999999999999998|0.12|0.12|0|0.3048|0.3048|False|2",
    ];

    [Fact]
    public void EveryEffect_WorkedOutFromTheSurface_IsTheColumnsOwn_ExactlyToTheBit()
    {
        var states = States().ToList();
        Assert.Equal(Recorded.Length, states.Count);
        for (int i = 0; i < states.Count; i++)
        {
            var (label, g, sub) = states[i];
            var f = Recorded[i].Split('|');
            Assert.Equal(f[0], label);
            Assert.Equal(int.Parse(f[11], CultureInfo.InvariantCulture), g.Layers.Count);
            var s = new Ground.Column(g, sub).Surface;
            string[] actual =
            [
                label, R(s.TraversalFactor), R(s.HazardDelta), R(s.SearchFactor(0, 0.3)), R(s.SearchFactor(0.02, 0.05)),
                R(s.ContactWettingRate(0)), R(s.ContactWettingRate(0.05)),
                R(s.SnowDepthM), R(s.WaterDepthM), R(s.DrinkableWaterM), s.Iced.ToString(), f[11],
            ];
            Assert.Equal(Recorded[i], string.Join("|", actual));
        }
    }

    /// Every passable tile of seed 17 on three days: each effect, the map's five values and the animal's water,
    /// hashed, as the world reads gave them before the surface: the frozen-river and open-lake rules are in it.
    [Fact]
    public void Underfoot_OnEveryTile_ReadsTheRecordedGround()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var sb = new StringBuilder();
        foreach (long minute in new[] { 3 * 1440L + 7, 40 * 1440L + 290, 75 * 1440L + 1000 })
        {
            w.Minute = minute;
            for (int x = 0; x < m.Width; x++)
                for (int y = 0; y < m.Height; y++)
                {
                    var t = new TileId(x, y);
                    if (!m.TerrainAt(t).IsPassable()) continue;
                    var s = Ground.Underfoot(w, t);
                    sb.Append($"{x},{y}|{R(s.TraversalFactor)}|{R(Traversal.SurfaceHazardDelta(w, t))}|{R(s.SearchFactor(0, 0.3))}"
                        + $"|{R(s.ContactWettingRate(0))}"
                        + $"|{R(s.SnowDepthM)}|{s.Crusted}|{R(s.MudLevel)}|{R(s.WaterDepthM)}|{s.Iced}|{R(s.SnowDepthM)}|{R(s.DrinkableWaterM)}\n");
                }
        }
        Assert.Equal("c429ead3cdb894a1cf3524a0117c712cd07cf994601f32f59a4e0f7526cfe83f",
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))));
    }

    /// States the effects are checked on: the golden weathers on every substrate, slush, crust, and a pond
    /// under several snow layers, frozen and liquid (where adding depths in another order would show).
    static IEnumerable<(string Label, GroundState State, SubstrateProfile Sub)> States()
    {
        var snow = new SurfaceWeather(15, 0.2, 0, 0.005 / 60, 0);
        var thaw = new SurfaceWeather(45, 0.3, 0.5, 0, 0);
        var freeze = new SurfaceWeather(10, 0.4, 0, 0, 0);
        var rain = new SurfaceWeather(40, 0.1, 0, 0, 0.010 / 60);
        var dry = new SurfaceWeather(45, 0.5, 0.4, 0, 0);
        var still = new SurfaceWeather(25, 0.1, 0, 0, 0);
        (string, SubstrateProfile)[] subs =
        [
            ("loam", SubstrateProfile.Loam), ("forestFloor", SubstrateProfile.ForestFloor), ("slope", SubstrateProfile.Slope),
            ("rock", SubstrateProfile.Rock), ("peat", SubstrateProfile.Peat), ("iceSheet", SubstrateProfile.IceSheet),
        ];
        foreach (var (name, sub) in subs)
        {
            var g = Ground.Baseline(sub);
            yield return ($"{name}-baseline", Clone(g), sub);
            foreach (var (step, weather, minutes) in new[] { ("snow", snow, 2 * 1440), ("slush", thaw, 300), ("thaw", thaw, 2 * 1440), ("crust", freeze, 1440),
                ("rain", rain, 1440), ("wet", still, 60), ("dry", dry, 2 * 1440), ("frozen", freeze, 720) })
            {
                Ground.Advance(g, sub, minutes, weather);
                yield return ($"{name}-{step}", Clone(g), sub);
            }
        }
        foreach (double frozenMinutes in new[] { 0.0, 60, 600 })
        {
            var peat = SubstrateProfile.Peat;
            var p = Ground.Baseline(peat, 0);
            new Ground.Column(p, peat).AddWater(0.12);
            Ground.Advance(p, peat, 1, still);
            if (frozenMinutes > 0) Ground.Advance(p, peat, (int)frozenMinutes, freeze);
            var settle = frozenMinutes > 0 ? still : new SurfaceWeather(33, 0.1, 0, 0, 0);
            new Ground.Column(p, peat).AddSnow(0.003);
            Ground.Advance(p, peat, 3 * 1440, settle);
            new Ground.Column(p, peat).AddSnow(0.004);
            Ground.Advance(p, peat, 1440, settle);
            new Ground.Column(p, peat).AddSnow(0.0017);
            yield return ($"pond-under-snow-{frozenMinutes}", Clone(p), peat);
            new Ground.Column(p, peat).Compact(0.6);
            yield return ($"pond-under-packed-snow-{frozenMinutes}", Clone(p), peat);
        }
        var deep = Ground.Baseline(SubstrateProfile.IceSheet);
        deep.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Water, ThicknessM = Ground.MaxStandingWaterDepthM, WaterSaturationPct = 1 });
        yield return ("open-water", deep, SubstrateProfile.IceSheet);
    }

    static GroundState Clone(GroundState s) => new()
    {
        Layers = [.. s.Layers.Select(l => new SurfaceLayer
        {
            Material = l.Material, ThicknessM = l.ThicknessM, CompactionPct = l.CompactionPct,
            WaterSaturationPct = l.WaterSaturationPct, FrozenFractionPct = l.FrozenFractionPct,
        })],
    };

    static string R(double d) => d.ToString("R", CultureInfo.InvariantCulture);
}
