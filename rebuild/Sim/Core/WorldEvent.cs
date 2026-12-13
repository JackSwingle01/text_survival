using System.Text.Json.Serialization;

namespace Survival;

/// A fact the simulation emits; log, notices, tile journals and memory all read the same stream.
/// Minute is when it really happened: an agent's action carries the step's starting minute, lazy
/// catch-up carries the minute it occurred, not when someone looked. Rely on stream order within a
/// minute, not on Minute exceeding the previous step's last minute. Every event has a Tile so it can be filed
/// in that tile's journal.
/// Saved inside tile journals: a new event type needs its line here, or filing it throws.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(EffectStarted), "effectstarted")]
[JsonDerivedType(typeof(EffectEnded), "effectended")]
[JsonDerivedType(typeof(BleedingStarted), "bleedingstarted")]
[JsonDerivedType(typeof(BleedingStopped), "bleedingstopped")]
[JsonDerivedType(typeof(DeprivationStarted), "deprivationstarted")]
[JsonDerivedType(typeof(DeprivationEnded), "deprivationended")]
[JsonDerivedType(typeof(Died), "died")]
[JsonDerivedType(typeof(Exhausted), "exhausted")]
[JsonDerivedType(typeof(FullyRested), "fullyrested")]
[JsonDerivedType(typeof(FireLit), "firelit")]
[JsonDerivedType(typeof(FireStartFailed), "firestartfailed")]
[JsonDerivedType(typeof(FuelAdded), "fueladded")]
[JsonDerivedType(typeof(FireBurnedToEmbers), "fireembers")]
[JsonDerivedType(typeof(FireDied), "firedied")]
[JsonDerivedType(typeof(Moved), "moved")]
[JsonDerivedType(typeof(Injured), "injured")]
[JsonDerivedType(typeof(Frostbitten), "frostbitten")]
[JsonDerivedType(typeof(CrossedThePass), "crossed")]
[JsonDerivedType(typeof(Gathered), "gathered")]
[JsonDerivedType(typeof(Dropped), "dropped")]
[JsonDerivedType(typeof(LeftBehind), "leftbehind")]
[JsonDerivedType(typeof(PutOnPile), "putonpile")]
[JsonDerivedType(typeof(PickedUp), "pickedup")]
[JsonDerivedType(typeof(PoolDiscovered), "pooldiscovered")]
[JsonDerivedType(typeof(TutorialShown), "tutorialshown")]
[JsonDerivedType(typeof(TreeFelled), "treefelled")]
[JsonDerivedType(typeof(Ate), "ate")]
[JsonDerivedType(typeof(UsedRemedy), "usedremedy")]
[JsonDerivedType(typeof(Drank), "drank")]
[JsonDerivedType(typeof(Washed), "washed")]
[JsonDerivedType(typeof(PouredOut), "pouredout")]
[JsonDerivedType(typeof(Butchered), "butchered")]
[JsonDerivedType(typeof(Killed), "killed")]
[JsonDerivedType(typeof(EncounterEnded), "encounterended")]
[JsonDerivedType(typeof(WoundedEscaped), "woundedescaped")]
[JsonDerivedType(typeof(Built), "built")]
[JsonDerivedType(typeof(ShelterCollapsed), "sheltercollapsed")]
[JsonDerivedType(typeof(ShelterTakenDown), "sheltertakendown")]
[JsonDerivedType(typeof(PlanRefused), "planrefused")]
[JsonDerivedType(typeof(NeedDropped), "needdropped")]
[JsonDerivedType(typeof(NeedStuck), "needstuck")]
[JsonDerivedType(typeof(JobHeld), "jobheld")]
[JsonDerivedType(typeof(JobClosed), "jobclosed")]
[JsonDerivedType(typeof(SkillLeveledUp), "skillup")]
[JsonDerivedType(typeof(Noticed), "noticed")]
[JsonDerivedType(typeof(Witnessed), "witnessed")]
[JsonDerivedType(typeof(Made), "made")]
[JsonDerivedType(typeof(TransformationFinished), "transformationfinished")]
[JsonDerivedType(typeof(TransformationStopped), "transformationstopped")]
[JsonDerivedType(typeof(ProjectAbandoned), "projectabandoned")]
[JsonDerivedType(typeof(SmallGameTaken), "smallgametaken")]
[JsonDerivedType(typeof(SnareCaught), "snarecaught")]
[JsonDerivedType(typeof(SnareChecked), "snarechecked")]
[JsonDerivedType(typeof(SnareBroken), "snarebroken")]
[JsonDerivedType(typeof(Gave), "gave")]
[JsonDerivedType(typeof(TalkEnded), "talkended")]
[JsonDerivedType(typeof(Answered), "answered")]
[JsonDerivedType(typeof(Asked), "asked")]
[JsonDerivedType(typeof(GoesFor), "goesfor")]
[JsonDerivedType(typeof(SleptBadly), "sleptbadly")]
[JsonDerivedType(typeof(FoundRemains), "foundremains")]
public abstract record WorldEvent(long Minute, TileId Tile);

public sealed record EffectStarted(long Minute, AgentId Who, TileId Tile, EffectKind Kind) : WorldEvent(Minute, Tile);
public sealed record EffectEnded(long Minute, AgentId Who, TileId Tile, EffectKind Kind) : WorldEvent(Minute, Tile);
/// The body's first injury began to bleed, or its last one clotted (Bleeding).
public sealed record BleedingStarted(long Minute, AgentId Who, TileId Tile) : WorldEvent(Minute, Tile);
public sealed record BleedingStopped(long Minute, AgentId Who, TileId Tile) : WorldEvent(Minute, Tile);
/// A store fell below its line, or a need was met: told across the person's whole minute, eating and drinking included.
public sealed record DeprivationStarted(long Minute, AgentId Who, TileId Tile, Deprivation Kind) : WorldEvent(Minute, Tile);
public sealed record DeprivationEnded(long Minute, AgentId Who, TileId Tile, Deprivation Kind) : WorldEvent(Minute, Tile);
public sealed record Died(long Minute, AgentId Who, TileId Tile) : WorldEvent(Minute, Tile);
public sealed record Exhausted(long Minute, AgentId Who, TileId Tile) : WorldEvent(Minute, Tile);
public sealed record FullyRested(long Minute, AgentId Who, TileId Tile) : WorldEvent(Minute, Tile);
/// Woken by too little company.
public sealed record SleptBadly(long Minute, AgentId Who, TileId Tile) : WorldEvent(Minute, Tile);
/// Who found what is left of one it had learned what to think of, on Tile: their body, their bones or their grave.
public sealed record FoundRemains(long Minute, AgentId Who, AgentId Dead, TileId Tile, SignKind Remains) : WorldEvent(Minute, Tile);

public sealed record FireLit(long Minute, FireId Fire, TileId Tile, AgentId By) : WorldEvent(Minute, Tile);
public sealed record FireStartFailed(long Minute, AgentId Who, TileId Tile, double ChancePct) : WorldEvent(Minute, Tile);
public sealed record FuelAdded(long Minute, FireId Fire, TileId Tile, AgentId By, Resource Fuel, double Kg, int Pieces = 0) : WorldEvent(Minute, Tile);
public sealed record FireBurnedToEmbers(long Minute, FireId Fire, TileId Tile) : WorldEvent(Minute, Tile);
/// Embers gone cold, or a torch burned out.
public sealed record FireDied(long Minute, FireId Fire, TileId Tile) : WorldEvent(Minute, Tile);

/// A crossing completed: the agent now stands on To, which is the event's Tile. FirstArrival: a person who had never stood on To.
public sealed record Moved(long Minute, AgentId Who, TileId From, TileId To, bool FirstArrival = false) : WorldEvent(Minute, To);
/// Kind and Site: the injury it left (none when clothing took it all); By: what dealt it.
public sealed record Injured(long Minute, AgentId Who, TileId Tile, string Region, DamageType Type, double Amount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InjuryKind? Kind = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InjurySite? Site = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Cause? By = null) : WorldEvent(Minute, Tile);
/// A hand's or a foot's frostbite has broken the skin (Injury.IsOpen): told once, not each minute it deepens.
public sealed record Frostbitten(long Minute, AgentId Who, TileId Tile, string Region, InjurySite Site) : WorldEvent(Minute, Tile);
public sealed record CrossedThePass(long Minute, AgentId Who, TileId Tile) : WorldEvent(Minute, Tile);

public sealed record Gathered(long Minute, AgentId Who, TileId Tile, string What,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LuckTier? Luck = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Density = null) : WorldEvent(Minute, Tile);
public sealed record TutorialShown(long Minute, AgentId Who, TileId Tile, Tutorial Tutorial,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Kg = null) : WorldEvent(Minute, Tile);
/// More than the pack could hold: the rest went on the tile's pile.
public sealed record Dropped(long Minute, AgentId Who, TileId Tile, string What) : WorldEvent(Minute, Tile);
public sealed record LeftBehind(long Minute, AgentId Who, TileId Tile, Resource Resource, double Kg, int Pieces = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CacheKind? From = null) : WorldEvent(Minute, Tile);
public sealed record PutOnPile(long Minute, AgentId Who, TileId Tile, Resource Resource, double Kg, int Pieces = 0) : WorldEvent(Minute, Tile);
/// Taken: by someone whose camp this was not, as it stood when they took it (Journal.IsNotable).
/// By: who took it, kept on the event since the taker may die or leave ("taken by a bear").
/// From: the kind of station it was taken off (Stations.Eat), null for the pile.
public sealed record PickedUp(long Minute, AgentId Who, TileId Tile, Resource Resource, double Kg, bool Taken, int Pieces = 0, Cause? By = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] StationKind? From = null) : WorldEvent(Minute, Tile);
/// A hidden pool found by searching. Only this agent now knows it.
public sealed record PoolDiscovered(long Minute, AgentId Who, PoolId Pool, string Name) : WorldEvent(Minute, Pool.Tile);
public sealed record TreeFelled(long Minute, AgentId Who, PoolId Pool) : WorldEvent(Minute, Pool.Tile);
/// Injury: the body screen's words for it, as it was.
public sealed record UsedRemedy(long Minute, AgentId Who, TileId Tile, Resource Remedy, string? Injury, RemedyEffect Effect) : WorldEvent(Minute, Tile);
public sealed record Ate(long Minute, AgentId Who, TileId Tile, Resource Food, double Kg, double Kcal, int Pieces = 0) : WorldEvent(Minute, Tile);
public sealed record Drank(long Minute, AgentId Who, TileId Tile, double Liters) : WorldEvent(Minute, Tile);
public sealed record PouredOut(long Minute, AgentId Who, TileId Tile, double Liters) : WorldEvent(Minute, Tile);
public sealed record Washed(long Minute, AgentId Who, TileId Tile, WashedIn In) : WorldEvent(Minute, Tile);
public sealed record Butchered(long Minute, AgentId Who, TileId Tile, int Carcass, bool Finished) : WorldEvent(Minute, Tile);

public sealed record SmallGameTaken(long Minute, AgentId Who, TileId Tile, Species Species, int Carcass) : WorldEvent(Minute, Tile);
/// A snare took one, out of its setter's sight: they learn of it by checking (SnareChecked).
public sealed record SnareCaught(long Minute, TileId Tile, SnareId Snare, AgentId SetBy, Species Species, int Carcass) : WorldEvent(Minute, Tile);
public sealed record SnareBroken(long Minute, TileId Tile, SnareId Snare, AgentId By, Species Species) : WorldEvent(Minute, Tile);
/// Caught: the animal taken out (by a broken snare, what is left), null for none. UsedUp, or BrokenBy (SnareBroken): it is gone.
public sealed record SnareChecked(long Minute, AgentId Who, TileId Tile, Species? Caught, bool UsedUp, Species? BrokenBy = null) : WorldEvent(Minute, Tile);
/// An animal member died on Tile: a carcass of this species and mass. By struck the blow; null if it bled out.
public sealed record Killed(long Minute, AgentId Agent, Species Species, double MassKg, TileId Tile, AgentId? By) : WorldEvent(Minute, Tile);
/// Result is from this agent's side; Rounds is minutes lasted.
/// Allies: the others who fought on its side.
public sealed record EncounterEnded(long Minute, AgentId Agent, TileId Tile, CombatResult Result, int Rounds, IReadOnlyList<AgentId> Allies) : WorldEvent(Minute, Tile);
/// A wounded animal left its herd as Agent: a trail to follow. Heading is the way it ran; null if nowhere in particular.
public sealed record WoundedEscaped(long Minute, AgentId Agent, Species Species, double Severity, TileId Tile,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Direction? Heading = null)
    : WorldEvent(Minute, Tile);

public sealed record SkillLeveledUp(long Minute, AgentId Who, TileId Tile, Skill Skill, int Level) : WorldEvent(Minute, Tile);
/// What changed on a remembered tile since the player last saw it (Memories.Receipt).
public sealed record Noticed(long Minute, AgentId Who, TileId Tile, Receipt Receipt) : WorldEvent(Minute, Tile);
/// What others did where the player stood, awake, this minute (Memories.Witness). Neither this nor Noticed is filed in a journal: each is a reading of one.
public sealed record Witnessed(long Minute, AgentId Who, TileId Tile, IReadOnlyList<WorldEvent> Seen) : WorldEvent(Minute, Tile);
public sealed record Gave(long Minute, AgentId Who, AgentId To, TileId Tile, Resource Resource, double Kg, int Pieces, bool Needed) : WorldEvent(Minute, Tile);
public enum TalkEnd { Left, FellAsleep, Died }
public sealed record TalkEnded(long Minute, AgentId Who, AgentId With, TileId Tile, int MinutesShared, TalkEnd Why) : WorldEvent(Minute, Tile);
public sealed record Answered(long Minute, AgentId Who, AgentId To, TileId Tile, Proposal Proposal, Answer Answer, Job? Job = null,
    double? Opinion = null, Stat? Need = null) : WorldEvent(Minute, Tile);
/// A person at Need asked another for water or food before going for its own (Proposals.Made).
public sealed record Asked(long Minute, AgentId Who, AgentId Of, TileId Tile, Stat For) : WorldEvent(Minute, Tile);
/// A person travelling with others set out from Tile on a plan at Need or worse: it says what for.
public sealed record GoesFor(long Minute, AgentId Who, TileId Tile, Stat For) : WorldEvent(Minute, Tile);
