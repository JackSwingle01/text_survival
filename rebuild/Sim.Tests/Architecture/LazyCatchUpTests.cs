using System.Reflection;
using System.Runtime.CompilerServices;

namespace Survival.Tests;

/// "No lazy catch-up unless it is necessary": time-driven state steps every world minute. A catch-up (state
/// worked out on read from a stored last-updated minute) needs a measurement and a place on CatchUps.
/// Every stored clock (a long or long? field or auto-property named ...Minute or ...Hour) is either a
/// listed catch-up or listed as not one, so a new one fails until someone says which it is.
public class LazyCatchUpTests
{
    const string Decision = "documentation/decisions/2026-11-30-no-lazy-catch-up-unless-necessary.md";

    /// A catch-up that stepping every minute is measured too slow for.
    internal sealed record CatchUp(string What);

    /// Every catch-up there is. Nothing new joins without a measurement and a decision.
    internal static readonly Dictionary<string, CatchUp> CatchUps = new()
    {
        ["GroundClassState.LastUpdatedMinute"] = new("the ground: every tile's snow and water, too many to step each minute"),
        ["Track.Minute"] = new("prints: every footprint on the map, faded on read"),
        ["EdgeTrodden.Minute"] = new("prints: a trodden edge's settling, worked out on read"),
        ["TileTrodden.Minute"] = new("prints: a trodden tile's settling, worked out on read"),
        ["World.TracksSweptHour"] = new("prints: the hourly sweep that drops faded ones"),
    };

    /// Stored clocks that are not catch-ups: when something happened, or a timer that is a fixed function of
    /// the minutes since it. No state is stepped from them through the sky or a body.
    static readonly Dictionary<string, string> NotCatchUps = new()
    {
        ["World.Minute"] = "the world's clock itself",
        ["World.PlayerBeganMinute"] = "when the player's game began",
        ["BandDawn.ReportMinute"] = "when a band's watched day reaches its dusk report",
        ["WeatherSample.Minute"] = "the minute a sample of the sky is for",
        ["HalvesKey.Minute"] = "the minute a route search's bare-tile prices are for",
        ["BodyState.DiedMinute"] = "when it died",
        ["BodyState.WoundsLivedThroughMinute"] = "the last minute a body lived, so no minute is lived twice",
        ["BodyState.StrideLivedThroughMinute"] = "the last minute a calm animal's stride lived ahead, so no minute is lived twice",
        ["Carcass.DiedMinute"] = "when it died",
        ["Grave.DugMinute"] = "when it was dug",
        ["SeenCarcass.DiedMinute"] = "when it died, as remembered",
        ["SeenBody.DiedMinute"] = "when they died, as remembered",
        ["OpinionCauseSeen.Minute"] = "when what moved an opinion happened",
        ["Ask.Minute"] = "when a person asked another for water or food",
        ["Carcass.LooseMinute"] = "when it was last broken free or cut: freezing to the ground is a timer from then",
        ["Mind.FledMinute"] = "when it fled",
        ["Mind.LastEncounterMinute"] = "when it last met someone",
        ["Mind.LastFedMinute"] = "when it last ate",
        ["Mind.DecidedMinute"] = "when its mind last chose: what it looked at since is news",
        ["Plan.StartedMinute"] = "when a plan started",
        ["PlanStep.DueMinute"] = "when a step's time limit runs out",
        ["FailedSource.Minute"] = "when a step failed at the source",
        ["Decision.Minute"] = "when a decision was made",
        ["ForageState.LastForagedMinute"] = "when it was last searched: regrowth is a fixed line from then",
        ["Grazing.Minute"] = "when it was last grazed: regrowth is a fixed line from then",
        ["SmallGameStock.Minute"] = "when small game was last taken: regrowth is a fixed line from then over the breeding season's days",
        ["SnareSeen.Minute"] = "when the setter last checked their snare: a memory's date, nothing caught up from it",
        ["TreeState.ClearedMinute"] = "when the stand was cleared: a timer",
        ["DenState.RaidedMinute"] = "when the den was last raided: it stands empty for a fixed time from then",
        ["StockState.LastTakenMinute"] = "when each piece was last taken: regrowth is a timer from then",
        ["StationProgress.FinishMinute"] = "a forecast of when work finishes",
        ["CombatUnit.SignalExpiresMinute"] = "when a signal lapses",
        ["CombatUnit.LastSignalMinute"] = "when the last signal was given",
        ["Find.Minute"] = "when something was found",
        ["Narrated.Minute"] = "when a line was told",
        ["WorldEvent.Minute"] = "when it happened",
        ["Receipt.SinceMinute"] = "since when a memory holds",
        ["SeenFood.Minute"] = "when it was noticed",
        ["Sighting.Minute"] = "when it was seen",
        ["SeenLast.Minute"] = "when one of its kind was last seen",
        ["Sign.MadeMinute"] = "when a sign was made",
        ["SeenSign.MadeMinute"] = "when a sign was made, as read",
        ["TileMemory.SeenMinute"] = "when it was seen",
        ["TileMemory.VisitedMinute"] = "when it was visited",
        ["TileMemory.HeardMinute"] = "when something was last heard there, asleep",
        ["SmallGameSeen.Minute"] = "when the small game was last hunted there",
        ["RememberedGround.SeenMinute"] = "when it was seen",
    };

    /// Name.Member for every stored clock in the Sim: a long, long?, or an array or collection of them, held in an
    /// instance field (records' and auto-properties' backing fields included), compiler-made closures left out.
    internal static IEnumerable<string> StoredClocks() =>
        typeof(World).Assembly.GetTypes()
            .Where(t => !t.IsDefined(typeof(CompilerGeneratedAttribute)) && !t.Name.Contains('<'))
            .SelectMany(t => t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(f => HoldsMinutes(f.FieldType))
                .Select(f => (Type: t, Name: MemberName(f)))
                .Where(m => m.Name.EndsWith("Minute") || m.Name.EndsWith("Hour")))
            .Select(m => $"{m.Type.Name}.{m.Name}")
            .Distinct()
            .Order(StringComparer.Ordinal);

    static bool HoldsMinutes(Type t) =>
        t == typeof(long) || t == typeof(long?)
        || t.IsArray && HoldsMinutes(t.GetElementType()!)
        || t.IsGenericType && t.GetGenericArguments().Any(HoldsMinutes);

    static string MemberName(FieldInfo f) =>
        f.Name.StartsWith('<') ? f.Name[1..f.Name.IndexOf('>')] : f.Name;

    internal static List<string> Problems(IEnumerable<string> clocks, IReadOnlyDictionary<string, CatchUp> catchUps,
        IReadOnlyDictionary<string, string> notCatchUps)
    {
        var found = clocks.ToList();
        var problems = found.Where(c => !catchUps.ContainsKey(c) && !notCatchUps.ContainsKey(c))
            .Select(c => $"{c} is a stored clock on neither list").ToList();
        if (problems.Count > 0)
            problems.Add($"Time-driven state steps every world minute ({Decision}). Step it; or, if it is only when " +
                "something happened and no state is worked out from it through the sky or a body, add it to " +
                "LazyCatchUpTests.NotCatchUps. A catch-up joins CatchUps only with a measurement that stepping is too slow.");
        foreach (var gone in catchUps.Keys.Where(k => !found.Contains(k)).Order(StringComparer.Ordinal))
            problems.Add($"{gone} is fixed: take it off LazyCatchUpTests.CatchUps");
        foreach (var gone in notCatchUps.Keys.Where(k => !found.Contains(k)).Order(StringComparer.Ordinal))
            problems.Add($"{gone} is gone: take it off LazyCatchUpTests.NotCatchUps");
        foreach (var both in notCatchUps.Keys.Where(catchUps.ContainsKey).Order(StringComparer.Ordinal))
            problems.Add($"{both} is on both lists");
        return problems;
    }

    [Fact]
    public void EveryStoredClock_IsAListedCatchUpOrListedAsNotOne()
    {
        var problems = Problems(StoredClocks(), CatchUps, NotCatchUps);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void ANewCatchUp_FailsNamingTheDecision()
    {
        var problems = Problems([.. StoredClocks(), "Cache.LastSpoiledMinute"], CatchUps, NotCatchUps);

        Assert.Equal(2, problems.Count);
        Assert.Equal("Cache.LastSpoiledMinute is a stored clock on neither list", problems[0]);
        Assert.Contains(Decision, problems[1]);
    }

    [Fact]
    public void ACatchUpThatIsGone_MustLeaveTheList()
    {
        var catchUps = new Dictionary<string, CatchUp>(CatchUps) { ["Gone.Minute"] = new("a catch-up") };
        var problems = Problems(StoredClocks(), catchUps, NotCatchUps);

        Assert.Equal(["Gone.Minute is fixed: take it off LazyCatchUpTests.CatchUps"], problems);
    }

    [Fact]
    public void OnlyTheGroundAndPrints_AreCatchUps()
    {
        var keys = CatchUps.Keys.Order(StringComparer.Ordinal);

        Assert.Equal(["EdgeTrodden.Minute", "GroundClassState.LastUpdatedMinute", "TileTrodden.Minute", "Track.Minute", "World.TracksSweptHour"], keys);
    }

    [Fact]
    public void TheDecisionRecord_Exists() =>
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(ArchitectureTests.SimSourceDir()))!, Decision)),
            $"{Decision} is gone: point LazyCatchUpTests at what replaced it");
}
