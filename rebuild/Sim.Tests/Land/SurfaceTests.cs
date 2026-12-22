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
        "loam-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.085732241170327|0|0|False|4",
        "loam-slush|4.897440426040193|0.05|0.09999999999999998|0.09999999999999998|0.029226672418355623|0.029226672418355623|0.896621809270143|0|0|False|4",
        "loam-thaw|1.5750106869807752|0.05|0.13509201689006334|0.09999999999999998|0.03962073096422513|0.03962073096422513|0.28830266103664554|0|0|False|2",
        "loam-crust|1.4806734362192147|0.15000000000000002|0.20002455943046127|0.09999999999999998|0.0023168746228061717|0.0023168746228061717|0.2666584801898462|0|0|False|2",
        "loam-rain|1.8801013795304697|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.25406199012008607|0.12097366507023986|0.12097366507023986|False|3",
        "loam-wet|1.855735505854039|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.2536602027626166|0.11505663527905562|0.11505663527905562|False|3",
        "loam-dry|1.141061161644588|0.05|0.7346221121066754|0.09999999999999998|0.06292577588795827|0.06292577588795827|0.059559221183404475|0.028900074781037052|0.028900074781037052|False|3",
        "loam-frozen|1.059375238009762|0.15000000000000002|0.8077095308125254|0.20625718487515265|0.0036878685004640265|0.0036878685004640265|0.05906999800749207|0.005026825054999454|0|True|3",
        "forestFloor-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "forestFloor-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.085732241170327|0|0|False|4",
        "forestFloor-slush|4.897440426040193|0.05|0.09999999999999998|0.09999999999999998|0.029226672418355623|0.029226672418355623|0.896621809270143|0|0|False|4",
        "forestFloor-thaw|1.5750106869807752|0.05|0.13509201689006334|0.09999999999999998|0.039176205800388574|0.039176205800388574|0.28830266103664554|0|0|False|2",
        "forestFloor-crust|1.4806734362192147|0.15000000000000002|0.20002455943046127|0.09999999999999998|0.002399426403453207|0.002399426403453207|0.2666584801898462|0|0|False|2",
        "forestFloor-rain|1.915256244388129|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.25406199012008607|0.13035976336779825|0.13035976336779825|False|3",
        "forestFloor-wet|1.894330624290788|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.2536602027626166|0.1253734959143859|0.1253734959143859|False|3",
        "forestFloor-dry|1.1795579250241988|0.05|0.6931348718467742|0.09999999999999998|0.07378047095192088|0.07378047095192088|0.059559221183404475|0.0427291548676708|0.0427291548676708|False|3",
        "forestFloor-frozen|1.059375238009762|0.15000000000000002|0.7840057780627167|0.09999999999999998|0.00914436763838901|0.00914436763838901|0.05906999800749207|0.012928075971602372|0.0069340257257559795|False|3",
        "slope-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "slope-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.085732241170327|0|0|False|4",
        "slope-slush|4.897440426040193|0.05|0.09999999999999998|0.09999999999999998|0.029226672418355623|0.029226672418355623|0.896621809270143|0|0|False|4",
        "slope-thaw|1.5750106869807752|0.05|0.13509201689006334|0.09999999999999998|0.03888514825383098|0.03888514825383098|0.28830266103664554|0|0|False|2",
        "slope-crust|1.4806734362192147|0.15000000000000002|0.20002455943046127|0.09999999999999998|0.0010096652515021675|0.0010096652515021675|0.2666584801898462|0|0|False|2",
        "slope-rain|1.4853989514283508|0.15000000000000002|0.19104123782434745|0.09999999999999998|0.052429878513986346|0.052429878513986346|0.25406199012008607|0.01559093060513146|0.01559093060513146|False|3",
        "slope-wet|1.4253115016446614|0.15000000000000002|0.2160704400145338|0.09999999999999998|0.04607685448257889|0.04607685448257889|0.2536602027626166|0.0076496505658721434|0.0076496505658721434|False|3",
        "slope-dry|1.0606104495560837|0.05|0.8213223364497866|0.2879340186987195|0.03882198458544823|0.03882198458544823|0.059559221183404475|0|0|False|2",
        "slope-frozen|1.059375238009762|0.15000000000000002|0.8227900059775237|0.29674003586514275|0.0012974247585995074|0.0012974247585995074|0.05906999800749207|0|0|False|2",
        "rock-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "rock-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.085732241170327|0|0|False|4",
        "rock-slush|4.897440426040193|0.05|0.09999999999999998|0.09999999999999998|0.029226672418355623|0.029226672418355623|0.896621809270143|0|0|False|4",
        "rock-thaw|1.5750106869807752|0.05|0.13199139579882802|0.09999999999999998|0.04201083229099608|0.04201083229099608|0.28830266103664554|0.0010335403637451003|0.0010335403637451003|False|3",
        "rock-crust|1.4806734362192147|0.15000000000000002|0.20002455943046127|0.09999999999999998|0|0|0.2666584801898462|0|0|False|2",
        "rock-rain|1.4749813329346078|0.15000000000000002|0.1993855274358688|0.09999999999999998|0.050024286006994545|0.050024286006994545|0.25406199012008607|0.012809500734624352|0.012809500734624352|False|3",
        "rock-wet|1.4253115016446614|0.15000000000000002|0.22090561515321727|0.09999999999999998|0.044607025835010514|0.044607025835010514|0.2536602027626166|0.00603792551964431|0.00603792551964431|False|3",
        "rock-dry|1.0606104495560837|0.05|0.8166442559819511|0.25986553589170636|0.0410241735440512|0.0410241735440512|0.059559221183404475|0.0015593601559451707|0.0015593601559451707|False|3",
        "rock-frozen|1.059375238009762|0.15000000000000002|0.8227900059775237|0.29674003586514275|0|0|0.05906999800749207|0|0|False|2",
        "peat-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "peat-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.085732241170327|0|0|False|4",
        "peat-slush|4.897440426040193|0.05|0.09999999999999998|0.09999999999999998|0.029226672418355623|0.029226672418355623|0.896621809270143|0|0|False|4",
        "peat-thaw|1.7636482058282705|0.05|0.09999999999999998|0.09999999999999998|0.07340560356192578|0.07340560356192578|0.28830266103664554|0.045632004452407234|0.045632004452407234|False|3",
        "peat-crust|1.6065241525576779|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.0268066566615196|0.0268066566615196|0.2666584801898462|0.040530905073880144|0.0323833208268995|False|3",
        "peat-rain|2.3685209265666427|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.25406199012008607|0.2595257864273007|0.25137820218032003|False|3",
        "peat-wet|2.36008137430485|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.2536602027626166|0.2580209074276151|0.24987332318063443|False|3",
        "peat-dry|1.8152422601210367|0.05|0.09999999999999998|0.09999999999999998|0.12|0.12|0.059559221183404475|0.2792317697229824|0.27108418547600177|False|3",
        "peat-frozen|1.7456673485359284|0.15000000000000002|0.09999999999999998|0.09999999999999998|0.12|0.12|0.05906999800749207|0.26096380356835136|0.24682216907552434|False|3",
        "iceSheet-baseline|1|0|1|1|0|0|0|0|0|False|1",
        "iceSheet-snow|6|0.05|0.09999999999999998|0.09999999999999998|0|0|1.085732241170327|0|0|False|4",
        "iceSheet-slush|4.897440426040193|0.05|0.09999999999999998|0.09999999999999998|0.029226672418355623|0.029226672418355623|0.896621809270143|0|0|False|4",
        "iceSheet-thaw|1.5750106869807752|0.05|0.13509201689006334|0.09999999999999998|0.036|0.036|0.28830266103664554|0|0|False|2",
        "iceSheet-crust|1.4806734362192147|0.15000000000000002|0.20002455943046127|0.09999999999999998|0|0|0.2666584801898462|0|0|False|2",
        "iceSheet-rain|1.4270043937481787|0.15000000000000002|0.23781402963974174|0.09999999999999998|0.036|0.036|0.25406199012008607|0|0|False|2",
        "iceSheet-wet|1.4253115016446614|0.15000000000000002|0.23901939171215014|0.09999999999999998|0.036|0.036|0.2536602027626166|0|0|False|2",
        "iceSheet-dry|1.0606104495560837|0.05|0.8213223364497866|0.2879340186987195|0.036|0.036|0.059559221183404475|0|0|False|2",
        "iceSheet-frozen|1.059375238009762|0.15000000000000002|0.8227900059775237|0.29674003586514275|0|0|0.05906999800749207|0|0|False|2",
        "pond-under-snow-0|1.136524333356293|0|0.8200565183690085|0.2803391102140511|0.03333978132072401|0.03333978132072401|0.025805590142758822|0.034175570400905006|0.034175570400905006|False|4",
        "pond-under-packed-snow-0|1.3620939270031858|0.04999437500000001|0.8573004848766764|0.5038029092600587|0.03333978132072401|0.03333978132072401|0.013390934640202853|0.034175570400905006|0.034175570400905006|False|4",
        "pond-under-snow-60|1.07074140907209|0.35|0.7448383198467975|0.09999999999999998|0.005955698574167589|0.005955698574167589|0.03786663298356213|0.047187260400838704|0|True|5",
        "pond-under-packed-snow-60|1.028278267655363|0.35|0.7820822863544654|0.09999999999999998|0.005955698574167589|0.005955698574167589|0.025451977481006156|0.047187260400838704|0|True|5",
        "pond-under-snow-600|1.07074140907209|0.35|0.720088260236943|0.09999999999999998|0.005687258685859299|0.005687258685859299|0.03786663298356213|0.05543728027079021|0|True|5",
        "pond-under-packed-snow-600|1.028278267655363|0.35|0.757332226744611|0.09999999999999998|0.005687258685859299|0.005687258685859299|0.025451977481006156|0.05543728027079021|0|True|5",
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
    /// hashed, as recorded under the sky's daily warming and cooling: the frozen-river and open-lake rules are in it.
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
        Assert.Equal("450d9eae80782b2b6076c869234d7f2d80cce7b4f6511eccf3bd6d9f4713622a",
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))));
    }

    /// States the effects are checked on: the golden weathers on every substrate, slush, crust, and a pond
    /// under several snow layers, frozen and liquid (where adding depths in another order would show).
    static IEnumerable<(string Label, GroundClassState State, SubstrateProfile Sub)> States()
    {
        var snow = TestKit.GroundSky(15, 0.2, 0, 0.005 / 60, 0);
        var thaw = TestKit.GroundSky(45, 0.3, 0.5, 0, 0);
        var freeze = TestKit.GroundSky(10, 0.4, 0, 0, 0);
        var rain = TestKit.GroundSky(40, 0.1, 0, 0, 0.010 / 60);
        var dry = TestKit.GroundSky(45, 0.5, 0.4, 0, 0);
        var still = TestKit.GroundSky(25, 0.1, 0, 0, 0);
        (string, SubstrateProfile)[] subs =
        [
            ("loam", TestKit.Loam), ("forestFloor", TestKit.ForestFloor), ("slope", TestKit.Slope),
            ("rock", SubstrateProfile.Rock), ("peat", TestKit.Peat), ("iceSheet", TestKit.IceSheet),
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
            var peat = TestKit.Peat;
            var p = Ground.Baseline(peat, 0);
            new Ground.Column(p, peat).AddWater(0.12);
            Ground.Advance(p, peat, 1, still);
            if (frozenMinutes > 0) Ground.Advance(p, peat, (int)frozenMinutes, freeze);
            var settle = frozenMinutes > 0 ? still : TestKit.GroundSky(33, 0.1, 0, 0, 0);
            new Ground.Column(p, peat).AddSnow(0.003);
            Ground.Advance(p, peat, 3 * 1440, settle);
            new Ground.Column(p, peat).AddSnow(0.004);
            Ground.Advance(p, peat, 1440, settle);
            new Ground.Column(p, peat).AddSnow(0.0017);
            yield return ($"pond-under-snow-{frozenMinutes}", Clone(p), peat);
            new Ground.Column(p, peat).Compact(0.6);
            yield return ($"pond-under-packed-snow-{frozenMinutes}", Clone(p), peat);
        }
        var deep = Ground.Baseline(TestKit.IceSheet);
        deep.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Water, ThicknessM = Ground.MaxStandingWaterDepthM, WaterSaturationPct = 1 });
        yield return ("open-water", deep, TestKit.IceSheet);
    }

    static GroundClassState Clone(GroundClassState s) => new()
    {
        Layers = [.. s.Layers.Select(l => new SurfaceLayer
        {
            Material = l.Material, ThicknessM = l.ThicknessM, CompactionPct = l.CompactionPct,
            WaterSaturationPct = l.WaterSaturationPct, FrozenFractionPct = l.FrozenFractionPct,
        })],
    };

    static string R(double d) => d.ToString("R", CultureInfo.InvariantCulture);
}
