using System.Collections;

namespace Survival.Tests;

/// The loader takes nothing on trust: enum values exactly as spelled, every field a row needs stated,
/// the dangerous defaults written out, ranges and agreements checked, no row nothing uses, and tables
/// nobody can change once loaded.
public class ContentStrictTests
{
    static string Edit(string json, string from, string to, bool all = false)
    {
        int at = json.IndexOf(from, StringComparison.Ordinal);
        Assert.True(at >= 0, $"no '{from}' to edit");
        return all ? json.Replace(from, to, StringComparison.Ordinal) : json[..at] + to + json[(at + from.Length)..];
    }

    static string BrokenIn(string file, string from, string to)
    {
        var files = Content.EmbeddedFiles();
        files[file] = Edit(files[file], from, to);
        return Assert.Throws<InvalidDataException>(() => Content.Parse(files)).Message;
    }

    [Fact]
    public void ADiscoveryText_RefusesAStorySlot()
    {
        var msg = BrokenIn("locations.json", "Someone was here.\"", "Someone was here. {story}\"");
        Assert.Contains("{story} is not a slot", msg);
    }

    // ---- 1. an enum value inside a row is one of its names, exactly ----

    [Theory]
    // Comma lists: the stock reader ORs them together ("Prey, Predator" was Predator; "Pine, Oak" was RawFish).
    [InlineData("species.json", "\"role\": \"Predator\"", "\"role\": \"Prey, Predator\"", "no Role 'Prey, Predator'")]
    [InlineData("species.json", "\"grazes\": [ \"grass\" ]", "\"grazes\": [ \"Pine, Oak\" ]", "no fodder 'Pine, Oak'")]
    [InlineData("species.json", "\"grazes\": [ \"BirchPolypore\"", "\"grazes\": [ \"SphagnumMoss, Usnea\"", "no fodder 'SphagnumMoss, Usnea'")]
    [InlineData("species.json", "\"grazes\": [ \"grass\" ]", "\"grazes\": [ \"Grass\" ]", "no fodder 'Grass'")]
    // Case: the stock reader matches names ignoring it.
    [InlineData("items.json", "\"slot\": \"Chest\"", "\"slot\": \"chest\"", "no EquipSlot 'chest'")]
    [InlineData("recipes.json", "\"of\": \"Stick\", \"count\": 4", "\"of\": \"stick\", \"count\": 4", "no Resource 'stick'")]
    [InlineData("forage.json", "\"resource\": \"Usnea\"", "\"resource\": \"usnea\"", "no Resource 'usnea'")]
    [InlineData("forage.json", "\"pasture\": { \"grass\": 2.4,", "\"pasture\": { \"grass\": -1,", "forage.json Open: pasture below 0")]
    [InlineData("accidents.json", "\"effect\": \"Dazed\"", "\"effect\": \"dazed\"", "no EffectKind 'dazed'")]
    [InlineData("discoveries.json", "\"work\": \"Salvage\"", "\"work\": \"salvage\"", "no StockKind 'salvage'")]
    [InlineData("locations.json", "\"placement\": \"Named\"", "\"placement\": \"named\"", "no Placement 'named'")]
    [InlineData("loot.json", "\"resource\": \"Stone\"", "\"resource\": \"stone\"", "no Resource 'stone'")]
    // Numbers, quoted or not.
    [InlineData("accidents.json", "\"type\": \"Blunt\"", "\"type\": \"1\"", "no DamageType '1'")]
    [InlineData("loot.json", "\"resource\": \"Stone\"", "\"resource\": 3", "written as its name")]
    [InlineData("discoveries.json", "\"Berries\"", "\"Berries, Pine\"", "no Resource 'Berries, Pine'")]
    public void Loader_RefusesAnEnumValue_NotSpelledAsItsName(string file, string from, string to, string named) =>
        Assert.Contains(named, BrokenIn(file, from, to));

    // ---- 1b. every resource is discrete or continuous, and every table counts it that way (#142) ----

    [Theory]
    [InlineData("items.json", "\"Stone\": { \"category\": \"Material\", \"form\": \"Discrete\", \"pieceKg\": [0.08, 1.5] }", "\"Stone\": { \"category\": \"Material\" }", "Stone is neither discrete nor continuous")]
    [InlineData("items.json", "\"Stone\": { \"category\": \"Material\", \"form\": \"Discrete\", \"pieceKg\": [0.08, 1.5] }", "\"Stone\": { \"category\": \"Material\", \"form\": \"Discrete\" }", "discrete Stone needs pieceKg")]
    [InlineData("items.json", "\"Stone\": { \"category\": \"Material\", \"form\": \"Discrete\", \"pieceKg\": [0.08, 1.5] }", "\"Stone\": { \"category\": \"Material\", \"form\": \"Discrete\", \"pieceKg\": [0.5, 0.2] }", "discrete Stone needs pieceKg")]
    [InlineData("items.json", "\"Water\": { \"category\": \"Water\", \"hydrationMlPerKg\": 1000, \"waterPct\": 1, \"form\": \"Continuous\" }", "\"Water\": { \"category\": \"Water\", \"hydrationMlPerKg\": 1000, \"form\": \"Continuous\", \"pieceKg\": [1, 2] }", "continuous Water has no pieces")]
    [InlineData("fire.json", "\"Charcoal\": {", "\"Tallow\": {", "fuel goes on a fire piece by piece, and Tallow is continuous")]
    [InlineData("recipes.json", "{ \"of\": \"Stone\", \"count\": 1 }", "{ \"of\": \"Stone\", \"g\": 300 }", "Stone is discrete: a count of pieces, never a weight")]
    [InlineData("recipes.json", "{ \"of\": \"Stone\", \"count\": 1 }", "{ \"of\": \"Stone\", \"count\": 1, \"kg\": 0.3 }", "Stone names kg")]
    [InlineData("recipes.json", "{ \"of\": \"PineResin\", \"g\": 30 }", "{ \"of\": \"PineResin\", \"count\": 3 }", "a discrete input, and only one, is a count")]
    [InlineData("recipes.json", "\"succeed:extra_product:HideStrip:1=.5\"", "\"succeed:extra_product:Sinew:1=.5\"", "extra_product Sinew is discrete")]
    [InlineData("recipes.json", "\"succeed:extra_product:HideStrip:1=.5\"", "\"succeed:extra_product:HideStrip:1.5=.5\"", "extra_product HideStrip is whole pieces")]
    [InlineData("recipes.json", "\"succeed:extra_product:HideStrip:1=.5\"", "\"succeed:extra_product:HideStrip:2=.5\"", "a piece of HideStrip would weigh")]
    [InlineData("recipes.json", "\"result\": { \"resource\": \"ScrapedHide\", \"count\": 1, \"sharePct\": 0.8 }", "\"result\": { \"resource\": \"ScrapedHide\", \"g\": 800 }", "a discrete result ScrapedHide is a sharePct")]
    [InlineData("recipes.json", "\"result\": { \"resource\": \"Tallow\", \"sharePct\": 0.6 }", "\"result\": { \"resource\": \"Tallow\", \"g\": 300, \"sharePct\": 0.6 }", "a continuous result Tallow is grams (g) or a sharePct")]
    [InlineData("recipes.json", "\"result\": { \"resource\": \"Tallow\", \"sharePct\": 0.6 }", "\"result\": { \"resource\": \"Tallow\", \"sharePct\": 1.5 }", "a continuous result Tallow is grams (g) or a sharePct")]
    [InlineData("recipes.json", "\"result\": { \"resource\": \"Tallow\", \"sharePct\": 0.6 }", "\"result\": { \"resource\": \"Tallow\", \"g\": 300 }", "or a share of its weight in a continuous one")]
    [InlineData("items.json", "\"tool\": \"Torch\", \"burnMinutes\": 60", "\"tool\": \"Torch\"", "a torch, and only a torch, burns (burnMinutes)")]
    [InlineData("items.json", "\"capacityBonusKg\": 0.5", "\"capacityBonusKg\": 0.5, \"burnMinutes\": 60", "a torch, and only a torch, burns (burnMinutes)")]
    [InlineData("items.json", "\"baseWeightKg\": 0.1, \"maxDurability\": 1, \"capabilities\": []", "\"baseWeightKg\": 0.5, \"maxDurability\": 1, \"capabilities\": []", "torch weighs 0.5 kg, above its lightest possible inputs")]
    [InlineData("forage.json", "{ \"resource\": \"Stone\", \"abundance\": 0.3, \"minKg\": 0.2, \"maxKg\": 0.4 }", "{ \"resource\": \"Stone\", \"abundance\": 0.3, \"minKg\": 0.02, \"maxKg\": 0.4 }", "a piece of Stone at 0.02-0.4 kg is outside its range")]
    public void Loader_RefusesAResource_NotCountedAsItsForm(string file, string from, string to, string named) =>
        Assert.Contains(named, BrokenIn(file, from, to));

    /// Waste and saving on a discrete input are whole pieces, no more than the recipe takes; on a continuous one, a
    /// share (#289). The refusal names the recipe and the outcome.
    [Theory]
    [InlineData("\"fail:waste_material:HideStrip:1=.05\"", "\"fail:waste_material:HideStrip:0.5=.05\"", "hide_belt", "fail:waste_material:HideStrip:0.5=0.05", "HideStrip is whole pieces")]
    [InlineData("\"fail:waste_material:HideStrip:1=.05\"", "\"fail:waste_material:HideStrip:3=.05\"", "hide_belt", "fail:waste_material:HideStrip:3=0.05", "3 pieces of HideStrip, above the 2 it takes")]
    [InlineData("\"succeed:save_material:Sinew:1=.10\"", "\"succeed:save_material:Sinew:.5=.10\"", "ivory_tipped_spear", "succeed:save_material:Sinew:0.5=0.1", "Sinew is whole pieces")]
    [InlineData("\"succeed:save_material:Sinew:1=.10\"", "\"succeed:save_material:Sinew:3=.10\"", "ivory_tipped_spear", "succeed:save_material:Sinew:3=0.1", "3 pieces of Sinew, above the 2 it takes")]
    [InlineData("\"fail:waste_material:PlantFiber:2=.08\"", "\"fail:waste_material:PlantFiber:1.5=.08\"", "cordage", "fail:waste_material:PlantFiber:1.5=0.08", "PlantFiber is whole pieces")]
    [InlineData("{ \"of\": \"PlantFiber|Sinew\", \"count\": 1 } ],\n  \"tools\": [\"Striking\"], \"faster\": [\"Cutting\"], \"requires\": [\"Light\"], \"minutes\": 25,\n  \"result\": { \"gear\": \"flint_knife\" },\n  \"outcomes\": [\"fail:waste_material:Flint:1=.10\"",
        "{ \"of\": \"PineResin|Sinew\", \"count\": 1, \"g\": 50 } ],\n  \"tools\": [\"Striking\"], \"faster\": [\"Cutting\"], \"requires\": [\"Light\"], \"minutes\": 25,\n  \"result\": { \"gear\": \"flint_knife\" },\n  \"outcomes\": [\"fail:waste_material:Sinew:1=.10\"",
        "flint_knife", "fail:waste_material:Sinew:1=0.1", "PineResin|Sinew is pieces or an amount")]
    public void Loader_RefusesWasteOrSaving_NotInTheInputsForm(string from, string to, string recipe, string outcome, string named)
    {
        var message = BrokenIn("recipes.json", from, to);
        Assert.Contains($"recipes.json {recipe}: {outcome}: {named}", message);
    }

    // ---- 1c. a repair works on pieces that wear, each kind by one recipe, none a tool of its own repair (#148) ----

    [Theory]
    [InlineData("\"repairs\": [\"crude_edge\", \"worn_knife\"", "\"repairs\": [\"ground_stone_axe\", \"worn_knife\"", "ground_stone_axe never wears")]
    [InlineData("\"repairs\": [\"crude_edge\", \"worn_knife\"", "\"repairs\": [\"hide_gloves\", \"worn_knife\"", "hide_gloves is repaired by another recipe too")]
    [InlineData("\"repairs\": [\"crude_edge\", \"worn_knife\"", "\"repairs\": [\"stone\", \"worn_knife\"", "stone gives a capability its own repair uses")]
    [InlineData("\"repairs\": [\"crude_edge\", \"worn_knife\"", "\"repairs\": [\"no_such\", \"worn_knife\"", "no gear kind 'no_such'")]
    [InlineData("\"restoresPct\": 0.5", "\"restoresPct\": 1.5", "restoresPct 1.5 is a share")]
    [InlineData("\"restoresPct\": 0.5", "\"restoresPct\": 0.5, \"gear\": \"obsidian_knife\"", "exactly one")]
    public void Loader_RefusesARepair_ThatCannotWork(string from, string to, string named) =>
        Assert.Contains(named, BrokenIn("recipes.json", from, to));

    // ---- 1c. a recipe worked by a station rolls nothing, takes one piece and names what drives it (#184) ----

    [Theory]
    [InlineData("recipes.json", "\"inputs\": [ { \"of\": \"RawMeat\", \"count\": 1 } ], \"tools\": [], \"requires\": [], \"minutes\": 15", "\"inputs\": [ { \"of\": \"RawMeat\", \"count\": 1 } ], \"tools\": [\"Cutting\"], \"requires\": [], \"minutes\": 15", "uses no tools")]
    [InlineData("recipes.json", "\"sharePct\": 1 },\n  \"outcomes\": [] },\n \"cook_fish\"", "\"sharePct\": 1 },\n  \"outcomes\": [\"fail=.1\"] },\n \"cook_fish\"", "has no outcome table")]
    [InlineData("recipes.json", "\"inputs\": [ { \"of\": \"RawMeat\", \"count\": 1 } ], \"tools\": [], \"requires\": [], \"minutes\": 15", "\"inputs\": [ { \"of\": \"RawMeat\", \"count\": 1 }, { \"of\": \"Stone\", \"count\": 1 } ], \"tools\": [], \"requires\": [], \"minutes\": 15", "has one input")]
    [InlineData("recipes.json", "\"inputs\": [ { \"of\": \"RawMeat\", \"count\": 1 } ], \"tools\": [], \"requires\": [], \"minutes\": 15", "\"inputs\": [ { \"of\": \"RawMeat\", \"count\": 2 } ], \"tools\": [], \"requires\": [], \"minutes\": 15", "a piece of a discrete resource from each piece")]
    [InlineData("recipes.json", "\"cook_meat\": { \"name\": \"Cook meat\", \"category\": \"Processing\", \"station\": \"Fire\", \"driver\": \"Heat\"", "\"cook_meat\": { \"name\": \"Cook meat\", \"category\": \"Processing\", \"station\": \"Fire\"", "names its driver")]
    [InlineData("recipes.json", "\"cook_meat\": { \"name\": \"Cook meat\", \"category\": \"Processing\", \"station\": \"Fire\", \"driver\": \"Heat\"", "\"cook_meat\": { \"name\": \"Cook meat\", \"category\": \"Processing\", \"driver\": \"Heat\"", "a driver with no station")]
    [InlineData("recipes.json", "\"cook_meat\": { \"name\": \"Cook meat\", \"category\": \"Processing\", \"station\": \"Fire\", \"driver\": \"Heat\"", "\"cook_meat\": { \"name\": \"Cook meat\", \"category\": \"Processing\", \"station\": \"Oven\", \"driver\": \"Heat\"", "no StationKind 'Oven'")]
    [InlineData("recipes.json", "\"result\": { \"resource\": \"Water\", \"g\": 1000, \"capG\": 4000 }", "\"result\": { \"resource\": \"Water\", \"g\": 1000 }", "up to a capG of at least its g")]
    [InlineData("recipes.json", "\"result\": { \"resource\": \"Water\", \"g\": 1000, \"capG\": 4000 }", "\"result\": { \"resource\": \"CookedMeat\", \"count\": 1, \"sharePct\": 1 }", "makes grams of Water")]
    [InlineData("recipes.json", "\"result\": { \"resource\": \"CookedFish\", \"count\": 1, \"sharePct\": 1 }", "\"result\": { \"resource\": \"CookedFish\", \"count\": 1, \"sharePct\": 1, \"capG\": 4000 }", "capG is for a station-worked recipe with no input")]
    [InlineData("fire.json", "\"Mound\": { \"room\": 3, ", "\"Mound\": { ", "room")]
    [InlineData("fire.json", "\"Mound\": { \"room\": 3, ", "\"Mound\": { \"room\": 0, ", "fire.json pits Mound: out of range")]
    public void Loader_RefusesAStationRecipe_ThatIsNotOnePieceRolledNothing_AndAPitWithNoRoom(string file, string from, string to, string named) =>
        Assert.Contains(named, BrokenIn(file, from, to));

    // ---- 1d. the rack: an amount up to a cap goes on, and a rack is built (#187) ----

    [Theory]
    [InlineData("\"result\": { \"resource\": \"DriedBerries\", \"count\": 7, \"sharePct\": 0.3 }", "\"result\": { \"resource\": \"DriedBerries\", \"g\": 150 }", "as a sharePct (0-1] of its input")]
    [InlineData("\"result\": { \"resource\": \"DriedBerries\", \"count\": 7, \"sharePct\": 0.3 }", "\"result\": { \"resource\": \"DriedBerries\", \"count\": 7, \"sharePct\": 1.3 }", "as a sharePct (0-1] of its input")]
    [InlineData("\"result\": { \"resource\": \"DriedBerries\", \"count\": 7, \"sharePct\": 0.3 }", "\"result\": { \"resource\": \"DriedBerries\", \"count\": 1, \"sharePct\": 0.3 }", "a piece of a discrete resource from each piece")]
    [InlineData("\"result\": { \"station\": \"Rack\" }", "\"result\": { \"station\": \"Fire\" }", "a placed station is a Rack")]
    [InlineData("\"result\": { \"station\": \"Rack\" }", "\"result\": { \"station\": \"Rack\", \"bedding\": \"Makeshift\" }", "exactly one")]
    [InlineData("\"result\": { \"station\": \"Rack\" }, \"outcomes\": []", "\"result\": { \"station\": \"Rack\" }, \"outcomes\": [\"fail=.1\"]", "a placed result has no outcomes")]
    public void Loader_RefusesADryingRecipe_OrARack_ThatCannotWork(string from, string to, string named) =>
        Assert.Contains(named, BrokenIn("recipes.json", from, to));

    // ---- 2. a row's fields are required, whatever kind of row it is ----

    [Theory]
    // Oak branches would catch on any fire at all.
    [InlineData("fire.json", "\"OakBranch\": { \"peakTempF\": 950, \"burnRateKgPerHour\": 0.6, \"minFireTempF\": 500, \"ignitionBonusPct\": 0 }",
        "\"OakBranch\": { \"peakTempF\": 950, \"burnRateKgPerHour\": 0.6 }", "minFireTempF")]
    [InlineData("fire.json", "\"minFireTempF\": 500, ", "", "minFireTempF")]
    // A fall with no target or kind of hit would land on a random part as blunt.
    [InlineData("accidents.json", "{ \"target\": \"Chest\", \"type\": \"Blunt\", \"amount\": 0.10 }", "{ \"amount\": 0.10 }", "target")]
    [InlineData("accidents.json", "{ \"target\": \"Chest\", \"type\": \"Blunt\", \"amount\": 0.10 }", "{ \"target\": \"Chest\", \"amount\": 0.10 }", "type")]
    // A species with no nose or no scent of its own would smell nothing, or never be smelled (spec "Scent").
    [InlineData("species.json", "\"smellFactor\": 2.5, \"baseScent\": 1.2, ", "\"baseScent\": 1.2, ", "smellFactor")]
    [InlineData("species.json", "\"smellFactor\": 2.5, \"baseScent\": 1.2, ", "\"smellFactor\": 2.5, ", "baseScent")]
    [InlineData("species.json", "\"baseScent\": 1.2, \"darkSightPct\": 0.5, ", "\"baseScent\": 1.2, ", "darkSightPct")]
    public void Loader_RefusesAStructRow_MissingAField(string file, string from, string to, string named) =>
        Assert.Contains(named, BrokenIn(file, from, to));

    // ---- 3. where leaving a field out would be the dangerous choice, it must be written ----

    [Theory]
    [InlineData("terrain.json", "\"Cliff\": { \"traversalMinutes\": 0, \"blocking\": true }", "\"Cliff\": { \"traversalMinutes\": 0 }", "blocking")]
    [InlineData("terrain.json", "\"softnessLevel\": 0.0, \"holdsStandingWater\": false }", "\"softnessLevel\": 0.0 }", "holdsStandingWater")]
    [InlineData("shelters.json", "\"isNatural\": false, \"isSnow\": true", "\"isNatural\": false", "isSnow")]
    // A row that left its holders out would apply to whatever a default guessed.
    [InlineData("effects.json", "\"Bloody\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": null, \"holders\": [\"Body\"]", "\"Bloody\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": null", "holders")]
    [InlineData("effects.json", "\"Pain\": { \"severityPerHour\": -0.15, \"treatmentAboveSeverity\": null,", "\"Pain\": { \"severityPerHour\": -0.15,", "treatmentAboveSeverity")]
    [InlineData("effects.json", "\"Fever\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": null, ", "\"Fever\": { \"severityPerHour\": 0, ", "treatmentAboveSeverity")]
    [InlineData("items.json", "\"Water\": { \"category\": \"Water\", \"hydrationMlPerKg\": 1000, \"waterPct\": 1, \"form\": \"Continuous\" }", "\"Water\": { \"category\": \"Water\", \"form\": \"Continuous\" }", "water Water needs its hydrationMlPerKg")]
    [InlineData("items.json", "\"maxDurability\": 3, ", "", "maxDurability")]
    // An axe that left its speed out would chop at some unstated rate (#145).
    [InlineData("items.json", "\"tool\": \"Axe\", \"chopFactor\": 1.5, ", "\"tool\": \"Axe\", ", "flint_axe: axes, and only axes, state their chopFactor")]
    [InlineData("items.json", "\"tool\": \"Knife\", \"weapon\": { \"damage\": 3.89", "\"tool\": \"Knife\", \"chopFactor\": 1, \"weapon\": { \"damage\": 3.89", "obsidian_knife: axes, and only axes, state their chopFactor")]
    [InlineData("items.json", "\"chopFactor\": 1.5", "\"chopFactor\": 0", "flint_axe: chopFactor 0 (above 0)")]
    [InlineData("discoveries.json", "\"kgPerUnit\": 0.4, \"respawnHoursPerUnit\": 168", "\"kgPerUnit\": 0.4", "a harvest's item needs respawnHoursPerUnit")]
    [InlineData("locations.json", "\"kgPerUnit\": 0.4, \"respawnHoursPerUnit\": 168", "\"kgPerUnit\": 0.4", "respawnHoursPerUnit")]
    [InlineData("terrain.json", ", \"trees\": { \"name\": \"Forest Trees\", \"minutesToFell\": 100 }", "", "trees")]
    // A food with no scent would draw nothing to a pile of it.
    [InlineData("items.json", "\"kcalPerKg\": 2500, \"scentLevel\": 0.5,", "\"kcalPerKg\": 2500,", "CookedMeat: food, and only food, states its scentLevel")]
    [InlineData("items.json", "\"Stone\": { \"category\": \"Material\", \"form\": \"Discrete\", \"pieceKg\": [0.08, 1.5] }", "\"Stone\": { \"category\": \"Material\", \"scentLevel\": 0.1, \"form\": \"Discrete\", \"pieceKg\": [0.08, 1.5] }", "Stone: food, and only food, states its scentLevel")]
    public void Loader_RefusesAPermissiveDefault_LeftOut(string file, string from, string to, string named) =>
        Assert.Contains(named, BrokenIn(file, from, to));

    // ---- 4. ranges, agreements, dead rows and the names code asks for ----

    [Theory]
    [InlineData("terrain.json", "\"Cliff\": { \"traversalMinutes\": 0", "\"Cliff\": { \"traversalMinutes\": 5", "a blocking edge adds no minutes")]
    [InlineData("locations.json", "\"traversal\": 0.6,", "\"traversal\": -0.6,", "traversal -0.6")]
    [InlineData("locations.json", "\"hazard\": 0.2,", "\"hazard\": 1.2,", "hazard 1.2 is not in 0-1")]
    [InlineData("effects.json", "\"Pain\": { \"severityPerHour\": -0.15", "\"Pain\": { \"severityPerHour\": 0.15", "severityPerHour 0.15 grows by itself")]
    [InlineData("effects.json", "\"Sight\": -0.4", "\"Sight\": 0.4", "Sight 0.4 is not a loss")]
    // A row names one or more holders, each once; only a row for bodies states what a body feels.
    [InlineData("effects.json", "\"Bloody\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": null, \"holders\": [\"Body\"]", "\"Bloody\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": null, \"holders\": []", "effects.json Bloody: holders []: one or more kinds of holder, each once")]
    [InlineData("effects.json", "\"Bloody\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": null, \"holders\": [\"Body\"]", "\"Bloody\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": null, \"holders\": [\"Body\", \"Body\"]", "effects.json Bloody: holders [Body, Body]")]
    [InlineData("effects.json", "\"Manipulation\": -0.2 }, \"holders\": [\"Body\"]", "\"Manipulation\": -0.2 }, \"holders\": [\"Item\"]", "effects.json Shivering: a row for no body states a body-only field")]
    [InlineData("effects.json", "\"Bloody\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": null, \"holders\": [\"Body\"]", "\"Bloody\": { \"severityPerHour\": 0, \"treatmentAboveSeverity\": 0.5, \"holders\": [\"Item\"]", "effects.json Bloody: a row for no body")]
    // An effect names a capacity or breath, and nothing else: not blood, not the gut, not the old names.
    [InlineData("effects.json", "\"Breath\": -0.1", "\"Digestion\": -0.1", "effects.json Cough bodyFunctions: Digestion is not a capacity or breath")]
    [InlineData("effects.json", "\"Breath\": -0.1", "\"Blood\": -0.1", "effects.json Cough bodyFunctions: Blood is not a capacity or breath")]
    [InlineData("effects.json", "\"Breath\": -0.1", "\"BloodPumping\": -0.1", "effects.json Cough bodyFunctions: no BodyFunction 'BloodPumping'")]
    [InlineData("species.json", "\"boldness\": 1.3,", "\"boldness\": -1.3,", "boldness and cohesion not below 0")]
    [InlineData("species.json", "\"smellFactor\": 2.5, \"baseScent\": 1.2", "\"smellFactor\": 0, \"baseScent\": 1.2", "smellFactor and baseScent above 0")]
    [InlineData("species.json", "\"smellFactor\": 2.5, \"baseScent\": 1.2", "\"smellFactor\": 2.5, \"baseScent\": 0", "smellFactor and baseScent above 0")]
    [InlineData("species.json", "\"baseScent\": 1.2, \"darkSightPct\": 0.5", "\"baseScent\": 1.2, \"darkSightPct\": 1.5", "darkSightPct in 0-1")]
    [InlineData("items.json", "\"kcalPerKg\": 1500, \"scentLevel\": 0.6", "\"kcalPerKg\": 1500, \"scentLevel\": -0.6", "RawMeat scentLevel -0.6 is not in 0-1")]
    [InlineData("items.json", "\"damage\": 4.84, \"class\": \"Pierce\"", "\"damage\": -4.84, \"class\": \"Pierce\"", "weapon damage -4.84 (above 0)")]
    [InlineData("items.json", "\"reachM\": 1.2,", "\"reachM\": -1.2,", "reachM -1.2")]
    [InlineData("items.json", "\"accuracy\": 0.45,", "\"accuracy\": 1.45,", "accuracy 1.45")]
    [InlineData("species.json", "\"reachM\": 2.5,", "\"reachM\": -2.5,", "reachM -2.5")]
    [InlineData("locations.json", "\"animals\": [\n      { \"animal\": \"Hare\", \"weight\": 0.6 }\n     ]", "\"animals\": []", "small game needs a density, and animals")]
    // Small game is ambient: a mix names no animal that lives as an agent, and every land terrain has one.
    [InlineData("locations.json", "{ \"animal\": \"Hare\", \"weight\": 0.6 }", "{ \"animal\": \"Fox\", \"weight\": 0.6 }", "Fox is not small game")]
    [InlineData("terrain.json", "{ \"animal\": \"Hare\", \"weight\": 1 }", "{ \"animal\": \"Hare\", \"weight\": 0 }", "terrain.json terrains Forest: small game needs a density, and animals of weight above 0")]
    [InlineData("terrain.json", "\n   \"smallGame\": { \"density\": 0.7, \"animals\": [ { \"animal\": \"Hare\", \"weight\": 1 } ] },", "", "terrain.json terrains Forest: land needs its small game")]
    // Role and way of living agree: a caribou herd does not hunt as a pack.
    [InlineData("species.json", "\"temperament\": \"never\", \"behavior\": \"Prey\", \"diet\": \"Herbivore\"", "\"temperament\": \"never\", \"behavior\": \"Pack\", \"diet\": \"Herbivore\"", "species.json Caribou: role Prey does not live as Pack")]
    [InlineData("species.json", "\"role\": \"Predator\"", "\"role\": \"Scavenger\"", "species.json Wolf: role Scavenger does not live as Pack")]
    public void Loader_RefusesAValueOutOfRange_OrRowsThatDisagree(string file, string from, string to, string named) =>
        Assert.Contains(named, BrokenIn(file, from, to));

    // ---- 2b. three diets, each with its foods; every herbivore with its grazing list (#122) ----

    [Theory]
    [InlineData("\"diet\": \"Herbivore\", \"grazes\": [ \"grass\" ],", "\"diet\": \"Herbivore\",", "species.json Bison: a herbivore needs a grazing list")]
    [InlineData("\"grazes\": [ \"grass\" ]", "\"grazes\": []", "species.json Bison: a herbivore needs a grazing list")]
    [InlineData("\"grazes\": [ \"grass\" ]", "\"grazes\": [ \"grass\", \"Berries\" ]", "species.json Bison: a grazing list names pasture fields or forage items, not both")]
    [InlineData("\"grazeKcalPerMinute\": 35", "\"grazeKcalPerMinute\": 0", "species.json Bison: a grazing list needs grazeKcalPerMinute above 0")]
    // No meat-eater lives on an abstract rate: small game is hunted (#697).
    [InlineData("\"grazeKcalPerMinute\": 0, \"strikeBackResolve\": -0.2, \"chaseLimitSeconds\": 240", "\"grazeKcalPerMinute\": 15, \"strikeBackResolve\": -0.2, \"chaseLimitSeconds\": 240", "species.json Wolf: a grazing list needs grazeKcalPerMinute above 0, and a rate needs a list")]
    [InlineData("\"diet\": \"Herbivore\"", "\"diet\": \"Browser\"", "no Diet 'Browser'")]
    [InlineData(",\n  \"Herbivore\": []", "", "species.json diets: no row for Herbivore")]
    [InlineData("\"Herbivore\": []", "\"Herbivore\": [ \"Berries\" ]", "species.json diets Herbivore: a herbivore eats from no pile, cache or carcass")]
    [InlineData("\"Carnivore\": [ \"RawMeat\", \"CookedMeat\", \"DriedMeat\", \"RawFish\", \"CookedFish\", \"DriedFish\" ]", "\"Carnivore\": []", "species.json diets Carnivore: needs its foods")]
    [InlineData("\"Omnivore\": [ \"RawMeat\"", "\"Omnivore\": [ \"Tinder\"", "species.json diets Omnivore: Tinder is not a food")]
    public void Loader_RefusesAHerbivoreWithNoGrazingList_OrADietWithNoFoodList(string from, string to, string named) =>
        Assert.Contains(named, BrokenIn("species.json", from, to));

    // ---- 2c. abilities and caches (#125) ----

    [Theory]
    [InlineData("species.json", "\"abilities\": [ \"Digs\" ]", "\"abilities\": [ \"Swims\" ]", "no Ability 'Swims'")]
    [InlineData("species.json", "\"abilities\": [ \"Hands\" ]", "\"abilities\": [ ]", "species.json Human: hands are a person's ability")]
    [InlineData("species.json", "\"abilities\": [ \"Flies\" ]", "\"abilities\": [ \"Flies\", \"Hands\" ]", "species.json Raven: hands are a person's ability")]
    [InlineData("shelters.json", "\"letsIn\": [ \"Digs\", \"Hands\" ]", "\"letsIn\": [ \"Digs\" ]", "shelters.json caches BuriedInSnow: every cache lets hands in")]
    [InlineData("shelters.json", "\"capacityKg\": 40", "\"capacityKg\": 0", "shelters.json caches RockCleft: capacityKg above 0")]
    [InlineData("shelters.json", "\"scentPct\": 0.1", "\"scentPct\": 1.5", "shelters.json caches IceCrevasse: scentPct, insulation")]
    [InlineData("shelters.json", ", \"buryDepthM\": 0.3", "", "shelters.json caches BuriedInSnow: buryDepthM above 0")]
    [InlineData("shelters.json", "\"breakInMinutes\": 0, \"scentPct\": 0.3", "\"breakInMinutes\": 0, \"buryDepthM\": 0.3, \"scentPct\": 0.3", "shelters.json caches RockCleft: buryDepthM above 0")]
    [InlineData("locations.json", "\"cache\": \"RockCleft\" }", "\"cache\": \"RockCleft\", \"chance\": 0.5 }", "cache Rock Cleft is placed when the world is made")]
    [InlineData("locations.json", "\"cache\": \"RockCleft\"", "\"cache\": \"Rockcleft\"", "no CacheKind 'Rockcleft'")]
    public void Loader_RefusesBadAbilities_AndBadCaches(string file, string from, string to, string named) =>
        Assert.Contains(named, BrokenIn(file, from, to));

    [Theory]
    [InlineData("forage.json", "\"MixedForest\": {", "\"Orphan\": { \"pasture\": { \"grass\": 0, \"shrub\": 0 }, \"items\": [ { \"resource\": \"Stone\", \"abundance\": 1, \"minKg\": 0.1, \"maxKg\": 0.2 } ] },\n \"MixedForest\": {", "forage.json Orphan: no terrain or cave forages it")]
    [InlineData("discoveries.json", "\"finds\": {", "\"finds\": {\n  \"Orphan\": { \"name\": \"Orphan\", \"work\": \"Salvage\", \"minutes\": 5, \"items\": [ { \"resource\": \"Stone\", \"kgPerUnit\": 0.2 } ] },", "discoveries.json finds Orphan: no draw finds it")]
    [InlineData("discoveries.json", "\"details\": {", "\"details\": {\n  \"orphan\": { \"name\": \"Orphan\", \"work\": \"Detail\", \"minutes\": 5, \"items\": [ { \"resource\": \"Stone\", \"kgPerUnit\": 0.2 } ] },", "discoveries.json details orphan: no terrain draws it")]
    [InlineData("accidents.json", "\"Sprains\": [", "\"Orphan\": [ { \"target\": \"Chest\", \"type\": \"Blunt\", \"amount\": 0.1 } ],\n \"Sprains\": [", "accidents.json Orphan: no crossing draws from it")]
    [InlineData("loot.json", "\"AbandonedCamp\": [", "\"Orphan\": [ { \"resource\": \"Stone\", \"kg\": [0.1, 0.2] } ],\n \"AbandonedCamp\": [", "loot.json Orphan: no place is salvaged with it")]
    [InlineData("species.json", "\"temperaments\": {", "\"temperaments\": {\n  \"orphan\": { \"base\": 0, \"perMember\": 0, \"hungryAt\": 1.1, \"starvingAt\": 1.1, \"hungerBonus\": 0, \"defendBonus\": 0, \"cap\": 0 },", "temperament orphan: no species has it")]
    public void Loader_RefusesARowNothingUses(string file, string from, string to, string named) =>
        Assert.Contains(named, BrokenIn(file, from, to));

    /// Found meat is a real carcass: no salvage, find or site stock holds raw meat.
    [Theory]
    [InlineData("loot.json", "\"TinderBundle\": [\n  { \"resource\": \"Tinder\"", "\"TinderBundle\": [\n  { \"resource\": \"RawMeat\"", "loot.json TinderBundle: raw meat comes only off a carcass")]
    [InlineData("discoveries.json", "{ \"resource\": \"Berries\", \"units\": 5,", "{ \"resource\": \"RawMeat\", \"units\": 5,", "discoveries.json BerryBush: raw meat comes only off a carcass")]
    public void Loader_RefusesRawMeat_AnywhereButACarcass(string file, string from, string to, string named) =>
        Assert.Contains(named, BrokenIn(file, from, to));

    /// NPCs are handed a stone axe and a flint knife by name: a rename fails at load, not at the first spawn.
    [Theory]
    [InlineData("ground_stone_axe", "stone_hatchet")]
    [InlineData("flint_knife", "flint_blade")]
    public void Loader_RefusesARename_OfGearTheCodeNames(string kind, string renamed)
    {
        var files = Content.EmbeddedFiles();
        foreach (var file in Content.Files) files[file] = files[file].Replace($"\"{kind}\"", $"\"{renamed}\"", StringComparison.Ordinal);
        Assert.Contains($"no gear kind '{kind}', which the code names", Assert.Throws<InvalidDataException>(() => Content.Parse(files)).Message);
    }

    // ---- 5. nothing loaded can be changed, however deep ----

    /// Every collection reachable from the tables is a read-only view, and none is a List or an array
    /// that could be cast back and written to.
    internal static IEnumerable<string> WritableCollections(object? node, string path, HashSet<object> seen)
    {
        if (node == null || node is string or Enum || node.GetType().IsPrimitive) yield break;
        if (!node.GetType().IsValueType && !seen.Add(node)) yield break;
        var type = node.GetType();
        if (node is IDictionary d)
        {
            if (!d.IsReadOnly) yield return $"{path} is a writable {type.Name}";
            foreach (DictionaryEntry e in d) foreach (var p in WritableCollections(e.Value, $"{path}.{e.Key}", seen)) yield return p;
            yield break;
        }
        if (node is IList list)
        {
            if (!list.IsReadOnly || node is Array) yield return $"{path} is a writable {type.Name}";
            for (int i = 0; i < list.Count; i++) foreach (var p in WritableCollections(list[i], $"{path}[{i}]", seen)) yield return p;
            yield break;
        }
        if (node is IEnumerable) { yield return $"{path} is a {type.Name}, not a read-only list or dictionary"; yield break; }
        if (type.IsGenericType && type.FullName!.StartsWith("System.ValueTuple", StringComparison.Ordinal))
        {
            foreach (var f in type.GetFields()) foreach (var p in WritableCollections(f.GetValue(node), $"{path}.{f.Name}", seen)) yield return p;
            yield break;
        }
        if (type.Namespace != nameof(Survival)) yield break;
        foreach (var prop in type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            if (prop.GetIndexParameters().Length == 0)
                foreach (var p in WritableCollections(prop.GetValue(node), $"{path}.{prop.Name}", seen)) yield return p;
    }

    [Fact]
    public void Content_InnerCollections_CannotBeCastBackAndWritten()
    {
        var found = WritableCollections(Content.Tables, "tables", new(ReferenceEqualityComparer.Instance)).ToList();
        found.AddRange(WritableCollections(new object[] { Content.Locations, Content.ById, Content.Loot, Content.PassStages, Content.CaveSites }.AsReadOnly(),
            "content", new(ReferenceEqualityComparer.Instance)));
        found.AddRange(Enum.GetValues<ButcherMode>().SelectMany(m => WritableCollections(Carcasses.ModeProps(m), $"ModeProps({m})", new(ReferenceEqualityComparer.Instance))));
        Assert.True(found.Count == 0, string.Join("\n", found.Take(40)));

        // The cases the review named, cast back the way a careless caller would.
        Assert.False(Content.Tables.Diets[Diet.Omnivore] is List<Resource>);
        Assert.False(SpeciesTable.Of(Species.Caribou).Grazes is List<Fodder>);
        Assert.False(Content.Tables.Forage["MixedForest"].Items is List<ForageItem>);
        Assert.False(Content.Tables.Accidents["Sprains"] is List<Accident>);
        Assert.False(Content.Tables.StartingClothes is List<KitGear>);
        Assert.False(Content.Tables.Sightings.Alert is List<double>);
        Assert.False(Content.Loot["AbandonedCamp"] is List<LootRoll>);
        var materials = Recipes.Get("branch_hut").Materials;
        Assert.Throws<NotSupportedException>(() => ((IList)materials)[0] = materials[0]);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<Resource, double>)Carcasses.ModeProps(ButcherMode.QuickStrip).YieldFactor).Clear());
    }
}
