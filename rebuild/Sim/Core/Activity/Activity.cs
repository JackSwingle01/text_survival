using System.Text.Json.Serialization;

namespace Survival;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
public abstract record Activity(AgentId Who);

public sealed record Wait(AgentId Who) : Activity(Who);
public sealed record Rest(AgentId Who) : Activity(Who);
public sealed record Sleep(AgentId Who) : Activity(Who);

public sealed record StartFire(AgentId Who, ToolType Tool, Resource Tinder, double TinderKg, double KindlingKg, PitType Pit = PitType.Open, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record AddFuel(AgentId Who, Resource Fuel, double Kg, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record LightTorch(AgentId Who) : Activity(Who);
public sealed record GatherCharcoal(AgentId Who) : Activity(Who);

public sealed record Gather(AgentId Who, int Pool, ForageFocus Focus = ForageFocus.General) : Activity(Who);
/// A carcass keeps the mode it was first butchered in.
public sealed record Butcher(AgentId Who, int Carcass, ButcherMode? Mode = null) : Activity(Who);
/// From: the thing on the tile it eats at, null for what it holds; grazing, Food is the first of what it grazes there.
public sealed record Eat(AgentId Who, Resource Food, double Kg, ChosenPieces? Pieces = null, LocationFeature? From = null) : Activity(Who);
/// Injury: its index among the region's injuries, read when the use begins (it takes effect then, as eating does).
public sealed record UseRemedy(AgentId Who, Resource Remedy, string? Region = null, int Injury = -1) : Activity(Who);
public sealed record Drink(AgentId Who, double Liters = Work.MaxDrinkLiters) : Activity(Who);
public sealed record Wash(AgentId Who) : Activity(Who);
/// Carried water poured on the ground, gone: what a skin holding Stagnant water is emptied by.
public sealed record PourOut(AgentId Who, double Liters) : Activity(Who);
public sealed record WalkAbout(AgentId Who) : Activity(Who);
public sealed record PutDown(AgentId Who, Resource Resource, double Kg, CacheId? Into = null, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record PickUp(AgentId Who, Resource Resource, double Kg, CacheId? From = null, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record Bury(AgentId Who, Resource Resource, double Kg, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record RepairCache(AgentId Who, CacheId Cache) : Activity(Who);
public sealed record DigOut(AgentId Who) : Activity(Who);
public sealed record BreakFree(AgentId Who, int Carcass) : Activity(Who);
public sealed record BuryBody(AgentId Who, LocationFeature Body) : Activity(Who);
public sealed record SearchBody(AgentId Who, AgentId Body) : Activity(Who);
public sealed record Wear(AgentId Who, string Gear) : Activity(Who);
public sealed record TakeOff(AgentId Who, string Gear) : Activity(Who);
public sealed record PutDownGear(AgentId Who, string Gear, CacheId? Into = null) : Activity(Who);
public sealed record PickUpGear(AgentId Who, string Gear, CacheId? From = null) : Activity(Who);

public sealed record HuntSmallGame(AgentId Who) : Activity(Who);
public sealed record SetSnare(AgentId Who, string Gear) : Activity(Who);
public sealed record CheckSnare(AgentId Who, SnareId Snare) : Activity(Who);
public sealed record TakeUpSnare(AgentId Who, SnareId Snare) : Activity(Who);
public sealed record RaidDen(AgentId Who, int Pool, DenWay Way) : Activity(Who);
public enum DenWay { Smoke, Reach }

public sealed record Hunt(AgentId Who, AgentId Prey) : Activity(Who);
public sealed record Fight(AgentId Who, CombatAction Action, int? Target = null, Cell? To = null) : Activity(Who);

/// Repeating it continues a crossing cut short; anything else abandons it.
public sealed record Travel(AgentId Who, Direction Dir) : Activity(Who);

public sealed record ImproveShelter(AgentId Who, ShelterStat Stat, Resource Material) : Activity(Who);
public sealed record PackTent(AgentId Who) : Activity(Who);

/// A new project or shelter job takes its materials at the start; one in the pack or left off takes none when picked up again. Target: a repair's gear kind.
public sealed record Make(AgentId Who, string Recipe, string? Target = null, IReadOnlyList<Resource>? Prefer = null) : Activity(Who);
public sealed record Abandon(AgentId Who, string Recipe, string? Target = null) : Activity(Who);

public sealed record PutOn(AgentId Who, string Recipe, RackId? Rack = null, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record TakeFinished(AgentId Who, RackId? Rack = null) : Activity(Who);
public sealed record TakeBack(AgentId Who, Resource Input, double Kg, RackId? Rack = null) : Activity(Who);
public sealed record StopWork(AgentId Who, string Recipe) : Activity(Who);

public sealed record Give(AgentId Who, AgentId To, Resource Resource, double Kg, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record AskFor(AgentId Who, AgentId From, Stat For, double Amount) : Activity(Who);
public sealed record ComeWithMe(AgentId Who, AgentId With) : Activity(Who);
public sealed record GoYourOwnWay(AgentId Who, AgentId With) : Activity(Who);
public sealed record WouldYou(AgentId Who, AgentId With, Goal Goal) : Activity(Who);
public sealed record Talk(AgentId Who, AgentId With) : Activity(Who);
