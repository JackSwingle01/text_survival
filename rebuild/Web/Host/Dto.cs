using System.Text.Json.Serialization;

namespace Survival.Web;

// The view: everything the page draws, as plain data. No Sim type crosses the boundary; names are
// the game's own words, numbers carry their units. ViewBuilder builds it fresh for every call.

/// What the client posts to Act. Exactly one of Verb, Advance, Stop or Look.
/// Verb: an id from the current view, which starts it; a combat Move also takes To.
/// Advance: run the activity under way for up to this many game minutes.
/// Stop: drop the activity under way, keeping what it did so far.
/// Minutes: with a Verb that offers Durations, how long to run it.
/// Look: a tile to read the menu of, in this view and every one after; it runs no time.
public sealed record ActDto(string? Verb = null, int? Advance = null, bool? Stop = null, CellDto? To = null, int? Minutes = null, int? Choice = null,
    CellDto? Look = null, int? Wait = null);

/// A new game as the new-game screen chooses it: its seed; whether a settling pass comes first, of Days with a band of People;
/// Camp people at the player's camp, from none to GameStart.MostAtCamp; and the Season it opens in, by name. What is left
/// out is the game's own start.
public sealed record NewGameDto(int Seed, bool Settle = false, int Days = SettlingPass.Days, int People = SettlingPass.People,
    int Camp = GameStart.Companions, string Season = nameof(Survival.Season.Summer));

/// How far a settling pass has got: the share done, the day it is in of how many, and whether
/// the player's game has begun. What became of the band is for a dev front end; the page shows the day alone.
/// Minutes: of the pass lived so far, which a replay stops it at.
public sealed record SettlingDto(double DonePct, int Day, int Days, bool Done, int Crossed, int Dead, int InValley, int Minutes);

public sealed record ViewDto(
    int Gen,
    long Minute,
    ClockDto Clock,
    FeelsDto Feels,
    IReadOnlyList<VitalDto> Vitals,
    IReadOnlyList<AlertDto> Alerts,
    PlaceDto Place,
    FireDto? Fire,
    double TorchLightTiles,
    IReadOnlyList<LocationFeatureDto> LocationFeatures,
    IReadOnlyList<VerbDto> Walk,
    IReadOnlyList<VerbDto> Tile,
    IReadOnlyList<VerbDto> PackVerbs,
    IReadOnlyList<VerbDto> Make,
    PackDto Pack,
    BodyDto Body,
    MapDto Map,
    CombatDto? Combat,
    ForageDto? Forage,
    UnderwayDto? Underway,
    ReceiptDto? Receipt,
    IReadOnlyList<LogDto> Log,
    string Outcome,
    DeathDto? Death,
    TileMenuDto? Look = null);

/// A known tile's sheet: every fact the player has of it, in its groups. Title: its
/// name, or its terrain. SeenMinute: when last seen, out of sight; null in
/// sight, where it shows the present. Out of sight it is built from memory and the map alone.
public sealed record TileSheetDto(int X, int Y, string Title, long? SeenMinute, IReadOnlyList<SheetGroupDto> Groups);
/// Open: shown open; a closed group is an expander.
public sealed record SheetGroupDto(string Title, bool Open, IReadOnlyList<SheetEntryDto> Entries);
/// One thing on the sheet: its own fact, and its facts beneath it. Opinion:
/// a person's, of the player, only while they stand on the player's tile. Parts: what a thing holds, shown shut until the player
/// opens it: shut, each part's fact, a total; open, each with its lines, what it is made of, beneath it.
public sealed record SheetEntryDto(SheetFactDto Fact, IReadOnlyList<SheetFactDto> Lines, OpinionDto? Opinion = null, IReadOnlyList<SheetEntryDto>? Parts = null);
/// What a person thinks of the player, -1 to 1, to two places: the survivor's own read of how they are regarded, by the
/// decision that the UI shows what a competent survivor would perceive. Causes: what moved it, the latest first, each a line with
/// its minute; none once they have faded or before anything has.
public sealed record OpinionDto(double Value, IReadOnlyList<SheetFactDto> Causes);
/// One fact, one line: an icon under icons/, a label, its value in words with units. Minute: when it was so, for a fact
/// older than the sheet.
public sealed record SheetFactDto(string Icon, string Label, string? Value = null, long? Minute = null);

/// Day is the run's day number; MinuteOfDay 0-1439. DaylightLevel is the open sky's light, 0-1.
/// LightAtMinute and DarkAtMinute are the minutes of day the sky next comes light and next goes dark;
/// DaylightLeftMinutes counts down to the dark, 0 in it. DuskFromMinute is when this evening's light first dims, to come or past;
/// Light is Weather.LightPhaseAt's word and DimLevel how dim the sky is for eyes and hands.
/// Front names the weather pattern the sky is in, never what it will do next.
/// Falling is WeatherSample.Precipitation, what falls from the open sky, and FallingPct how hard, 0-1.
public sealed record ClockDto(int Day, int MinuteOfDay, string Season, string Sky, double AirF, double WindMph, string WindDirection,
    double DaylightLevel, int LightAtMinute, int DarkAtMinute, int DaylightLeftMinutes, int DuskFromMinute, string Light, double DimLevel, string Front,
    string Falling, double FallingPct);

/// What the air feels like on the player: the base air, then each thing that moves it, summing to TotalF.
public sealed record FeelsDto(double TotalF, IReadOnlyList<FeelsTermDto> Terms);
public sealed record FeelsTermDto(string Name, double DeltaF);

/// Stat: warmth, food, water, rest, company, vitality. Pct 0-1 for the bar. Details: the hover lines, one fact each. No priority: want,
/// need and critical are how an NPC ranks what to see to, not what the player is shown. WantPct, NeedPct: where company, whose lines are
/// its own, turns low and critical on the bar, its Want and Need lines; the rest share the page's.
public sealed record VitalDto(string Stat, double Pct, IReadOnlyList<string> Details, double? WantPct = null, double? NeedPct = null);

/// Kind: danger, cold or warn. Rank orders them, higher first. Lines: the hover detail.
public sealed record AlertDto(string Id, string Text, string Kind, int Rank, string Icon, IReadOnlyList<string> Lines);

public sealed record PlaceDto(string Name, string Terrain, int X, int Y, bool Camp, bool Dark, string? Story);

/// Fuel: what is in the fire by kind, burning or waiting to; EmberHours: how long the embers last once the flames are out.
public sealed record FireDto(string Phase, bool Burning, double FuelHours, double TemperatureF, double CharcoalKg,
    IReadOnlyList<FireFuelDto> Fuel, double EmberHours);
public sealed record FireFuelDto(string Name, double Kg, bool Burning, double Hours);

/// One thing on the tile: its conditions, the action shown for it or Interact, and its menu.
/// Icon: the picture the tile menu shows a person, an animal or a pool by; null for the rest, which the page shows by Kind.
/// Unfinished: a pile's unfinished work in words, which no verb in Menu names; null for the rest.
public sealed record LocationFeatureDto(string Kind, string Name, IReadOnlyList<ConditionDto> Conditions, string? Action, bool Interact,
    IReadOnlyList<VerbDto> Menu, string? Icon, IReadOnlyList<string>? Unfinished);
public sealed record ConditionDto(string Name, bool Blocking);

/// One verb. Id is what the client posts back. Kind is the activity's family, for icons and keys only.
/// Minutes: what it runs for, or null for work that stops itself. Refused: why it cannot start now.
/// Uses: what it takes from the pack, in words, where the verb says.
/// Durations: the minutes it can be run for, where how long is the player's choice.
/// CoreAfterDurationsF: on a sleep, the core forecast after each of Durations, as things stand now.
/// Progress: on a Take back, how the piece on the station is going.
/// Does: what it would do, a line a fact.
/// Icon: a fight move's icon, the screen's choice for its action; other verbs take theirs from Kind.
public sealed record VerbDto(string Id, string Label, string Kind, int? Minutes, string? Refused,
    OddsDto? Odds = null, TripDto? Trip = null, MakeDto? Make = null, string? Dir = null,
    IReadOnlyList<string>? Uses = null, IReadOnlyList<int>? Durations = null, ProgressDto? Progress = null, IReadOnlyList<string>? Does = null,
    string? Resource = null, string? Gear = null, IReadOnlyList<VariantDto>? Variants = null,
    IReadOnlyList<double>? CoreAfterDurationsF = null, string? Icon = null);
/// One way to do a verb, posted back by its index as ActDto.Choice.
public sealed record VariantDto(string Label, string? Refused, int? Minutes);

/// FinishMinute: the world minute it is forecast to finish, or null when it will not as things stand.
/// Why: why it is slower than its recipe's time, or null.
public sealed record ProgressDto(long? FinishMinute, string? Why);

/// The forage ground here, as the forage screen draws it. Quality: the ground's word, once foraged here. Effort: how
/// hard the player has searched the tile, never what is left. Foci: a verb for each focus on offer, General last, each
/// with its sub-category hint. Yield: what a minute's search brings against an unhindered one.
public sealed record ForageDto(string? Quality, string Effort, IReadOnlyList<FocusDto> Foci, string? WalkVerb,
    OddsDto Yield);
public sealed record FocusDto(string Focus, string Hint, string Verb);

/// A bet as its factors: start at BasePct, apply each term, clamp. DeltaPct is each
/// term's signed share, so BasePct plus the deltas is RawPct; TotalPct is that clamped.
public sealed record OddsDto(string Base, double BasePct, IReadOnlyList<OddsTermDto> Terms, double RawPct, double TotalPct, bool Capped);
public sealed record OddsTermDto(string Factor, string Op, double Value, double DeltaPct);

/// A crossing's minutes as their terms, zeros left out; they sum to TotalMinutes. Risk: the injury odds this
/// crossing rolls, when there is any.
public sealed record TripDto(int TotalMinutes, IReadOnlyList<TripTermDto> Terms, string To, bool ToKnown, OddsDto? Risk = null);
public sealed record TripTermDto(string Factor, int Minutes);

/// A recipe and its odds table: every outcome's odds; what is left is the plain result. Target: the gear kind a
/// repair works on, which with Recipe names the entry.
public sealed record MakeDto(string Recipe, string Name, string Category, int WorkMinutes, IReadOnlyList<string> Materials,
    IReadOnlyList<string> Tools, IReadOnlyList<string> Requires, string Result, double PlainPct, IReadOnlyList<MakeOutcomeDto> Outcomes,
    double? ProgressPct, string? Target = null, IReadOnlyList<FactDto>? Facts = null);
public sealed record MakeOutcomeDto(string Text, bool Succeeds, bool FailureLike, OddsDto Odds);

/// PackKg: what counts against the pack's capacity, so not the water, which hangs apart in its containers.
public sealed record PackDto(double PackKg, double CapacityKg, IReadOnlyList<StackDto> Stacks, IReadOnlyList<GearDto> Gear,
    IReadOnlyList<GearDto> Worn, IReadOnlyList<ProjectDto> Projects);
/// Amount in words: a discrete resource's count, a continuous one's grams or kilos.
/// Kind: its category or tinder, for the page's colour; Facts: Items.Facts.
public sealed record StackDto(string Resource, string Name, double Kg, string Amount, string Kind, IReadOnlyList<FactDto> Facts);
/// Holds: a water container's water in words, from Names.WaterHeld; null for anything else.
public sealed record GearDto(string Kind, string Name, double ConditionPct, string? Slot, double Kg, string Category, IReadOnlyList<FactDto> Facts,
    string? Holds = null);
public sealed record FactDto(string Label, string Value);
public sealed record ProjectDto(string Recipe, string Name, double ProgressPct);

public sealed record BodyDto(double CoreTempF, double BloodPct, double CaloriesKcal, double HydrationMl, double RestedPct,
    IReadOnlyList<EffectDto> Effects, IReadOnlyList<BodyFunctionDto> Impaired, IReadOnlyList<InjuryDto> Injuries,
    IReadOnlyList<SkillDto> Skills, ClothingDto Clothing);
/// What the clothing bar shows. Its heat store: Pct, how full, 0 to 1; CapacityF, what it holds when full, in degrees of
/// core warmth. Clo: its insulation.
public sealed record ClothingDto(double Pct, double CapacityF, double Clo);
/// Text: as the body screen lists it; Kind: its InjuryKind as a code, for the page's flash; Cause: what dealt
/// it; Dealt: the minute its latest blow landed or frostbite broke the skin, which the page marks as new until
/// the body is looked at; Severity: how bad, 0 to 1, which sizes the page's feedback as it lands.
public sealed record InjuryDto(string Text, string Kind, string? Cause, long? Dealt, double Severity);
/// Lines: what the effect does now, for its tooltip; none for a deprivation, whose need says it.
public sealed record EffectDto(string Name, double Severity, IReadOnlyList<string> Lines);

/// The facts of a death, and no lesson. Cause: what ended the body; By: the attacker, where there was one. Injuries as
/// the body screen words them; Effects with their severity; Needs: only those past their Need line, each with its value.
/// Day and MinuteOfDay: when it died.
public sealed record DeathDto(string Cause, string? By, IReadOnlyList<string> Injuries, IReadOnlyList<EffectDto> Effects,
    IReadOnlyList<FactDto> Needs, string Place, int Day, int MinuteOfDay);
public sealed record BodyFunctionDto(string Name, double Pct);
public sealed record SkillDto(string Name, int Level);

/// The map the page draws: as a person knows it, or in observer mode as it truly is, as MapView.Truth says.
/// As the player knows it: Known: one character per tile, row by row, Width to a row: '.'
/// for never seen, otherwise the terrain's code from TerrainCodes. Visible: the indices in sight now, y*Width+x.
/// Everything else is memory: places as last seen, sightings with their minute. Surface: the ground of
/// each known tile with anything on it, in tile order: in sight, as it is now; out
/// of sight, as last seen. A known tile that is not listed is bare, dry ground.
/// FrozenWater: the known lake and deep-water tiles that are ice, in tile order: in sight, now;
/// out of sight, when last seen. A known one not listed is open water.
/// Edges: the ravines and cliffs beside a known tile, a cliff seen from above or below.
/// Trails: the worn routes between two known tiles, in edge order: touching a tile in sight, as they are now;
/// otherwise as last seen. A pair not listed has no route worn.
public sealed record MapDto(int Width, int Height, string Known, IReadOnlyList<int> Visible, int? CampX, int? CampY,
    IReadOnlyList<PlaceMarkDto> Places, IReadOnlyList<SightingDto> Sightings, IReadOnlyList<TrackDto> Tracks,
    IReadOnlyList<NamedDto> Named, IReadOnlyList<SurfaceDto> Surface, IReadOnlyList<int> FrozenWater,
    IReadOnlyList<EdgeDto> Edges, IReadOnlyList<TrailDto> Trails);

/// A ravine or cliff between two 4-adjacent tiles A and B, drawn along their shared boundary. Kind: ravine or cliff.
public sealed record EdgeDto(int Ax, int Ay, int Bx, int By, string Kind);

/// A worn route between two 4-adjacent tiles A and B, drawn from centre to centre. Tier: trace, path or trail.
public sealed record TrailDto(int Ax, int Ay, int Bx, int By, string Tier);

/// One known tile's ground. I: its index, y*Width+x. SnowCm: lying snow; Crust: its top refrozen;
/// MudLevel: 0-1 on bare ground; WaterCm: standing water, ice included; Ice: that water mostly frozen;
/// TroddenLevel: 0-1 packed by time spent on it, from Tracks.TroddenTileAt, else left out.
/// WorkedLevel, GrazedLevel, FelledLevel, PickedLevel: 0-1, how much of the ground is used that way, from the used-ground
/// signs the person holds, as they last read them, in sight or not.
/// Zeros and falses are left out: every view lists every known tile's ground, mostly snow alone.
public sealed record SurfaceDto(int I,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double SnowCm,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Crust,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double MudLevel,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double WaterCm,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Ice,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double TroddenLevel = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double WorkedLevel = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double GrazedLevel = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double FelledLevel = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double PickedLevel = 0);

/// A remembered tile with something on it. Fire: the phase as last seen; FireLightTiles: how far its flame lights the ground, for one in sight now; 0 without a flame. FireHoursLeft: the fuel
/// reckoned when last beside it, aged to now; null when not known to be burning. SeenMinute: when.
/// Station: "working" or "ready", as last seen beside it; null with nothing at its fire or racks. StationWhat and StationIcon:
/// the resource Stations.Mark names, and its icon.
/// Carcass: one with meat on it; Bones: one picked clean. Body: a dead person. Grave: a dead person's grave. Discovery: a hidden stock the person discovered here. Bedding: its name, as last seen beside it.
/// SmallGame: the small game's word as last hunted here, at SmallGameMinute.
public sealed record PlaceMarkDto(int X, int Y, long SeenMinute, string? Fire, double? FireHoursLeft, string? Shelter, bool Carcass,
    bool Pile, bool Den, bool Hurt, string? Station = null, string? Forage = null, bool Bones = false, bool Body = false, bool Rack = false,
    bool Cache = false, bool Discovery = false, string? Bedding = null, bool Snare = false, string? SmallGame = null, long? SmallGameMinute = null,
    string? StationWhat = null, string? StationIcon = null, bool Grave = false, double FireLightTiles = 0);
/// Name: a person's, where it is one. Activity: what a herd or a person was doing when seen, and which way a walk headed, with its icon.
/// TorchLightTiles: how far the torch of a person in sight now lights the ground; 0 for no torch alight, or once only remembered.
public sealed record SightingDto(int X, int Y, string Species, int Count, long Minute, string? Name = null, string? Activity = null, string? ActivityIcon = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double TorchLightTiles = 0);
/// Prints on a tile in sight near the player. Maker: the species' name; Print: how they are
/// drawn, Words.PrintOf's word. Traffic: how many passed, as the
/// prints read. Heading: the way the net traffic went; Pattern: heading for one way,
/// northsouth, eastwest or mixed. FreshnessPct: 1 just made.
public sealed record TrackDto(int X, int Y, string Maker, string Print, string Reading, long AgeMinutes, int Traffic, string Heading, string Pattern,
    double FreshnessPct);
public sealed record NamedDto(int X, int Y, string Name);

/// The fight the player is in. Grid cells are metres, 0..Size-1. Actions: every round action with its
/// refusal; Move takes a cell. Target is the unit faced; Targets every enemy that could
/// be, nearest first, each with the verb that turns to face it, which costs the round. Lines: what this
/// fight's rounds told, oldest first.
public sealed record CombatDto(int Size, int Round, IReadOnlyList<UnitDto> Units, IReadOnlyList<VerbDto> Actions, string Zone,
    double TargetM, int? Target, double MoveM, IReadOnlyList<TargetDto> Targets, ChaseDto? Chase, IReadOnlyList<LogDto> Lines);
/// Someone has just run from the player: whom, and the odds of running it down if they give chase,
/// how long the chase would take and how far they would run.
public sealed record ChaseDto(int Index, string Name, double Pct, double Seconds, double Metres);
/// An enemy the player could face: its unit index, how far, whether it is faced now, and the Turn verb.
public sealed record TargetDto(int Index, string Name, double DistanceM, bool Facing, VerbDto Turn);
/// State is Combat.StateOf's word.
public sealed record UnitDto(int Index, int Team, string Species, string Name, int X, int Y, bool InField, bool IsPlayer,
    string State, string Condition, string? Weapon);
public sealed record CellDto(int X, int Y);

/// A timed action under way: what it is, how far along. Finished once it stopped. Outcome, once
/// finished: Sim's StepOutcome, or stopped when the client stopped it. Reason:
/// the stop in the game's words, null when it simply ran its time; a
/// round that ended the fight gives the fight's end as Narration tells it.
/// Finds: a forage's haul so far, by resource with how many finds and how much.
public sealed record UnderwayDto(string Label, string Kind, int DoneMinutes, int? TotalMinutes, bool Finished, string? Outcome, string? Reason,
    int? FromX, int? FromY, string? Dir, IReadOnlyList<FindDto>? Finds = null);
/// Category: fuel, tinder, food, medicine, material or water, for its colour and icon. Quantity: how much, under
/// its name on the find's card: pieces counted, the rest measured.
public sealed record FindDto(string Resource, string Name, string Category, int Count, double Kg, string Quantity);

/// On waking: what happened where the player slept, unheard, and what changed there.
public sealed record ReceiptDto(string Title, long? SinceMinute, long Minute, bool Full, IReadOnlyList<LogDto> Lines);

/// One line of the journal. Kind: plain, bad, good or rare. Icon: an icon path under icons/.
public sealed record LogDto(long Minute, string Text, string Kind, string Icon);

// ---- Observer mode: development only, a world with no player drawn as it truly is ----

/// A new observer world: what the spawn tool can make, and the first view.
public sealed record ObserverStartDto(IReadOnlyList<SpawnableDto> Spawnables, ObserverViewDto View);
/// One kind of thing the spawn tool can put on a tile. Id is what Spawn takes.
public sealed record SpawnableDto(string Id, string Label);

/// The observer's view after every call. The map is fetched apart, and is
/// stale once Minute passes the minute it was fetched at. Places: every unattended fire, shelter, carcass
/// and pile, as they are now, since the truth map carries none.
/// A band's view only: Visible, the tiles in its sight now as MapDto.Visible gives them, so the fog follows it without the map;
/// Explored, the tiles its members have each seen, summed: when it grows the map has ground it lacks;
/// Pile, the camp's stores as they are now.
public sealed record ObserverViewDto(long Minute, ClockDto Clock, IReadOnlyList<ActorDto> Actors, IReadOnlyList<PlaceMarkDto> Places,
    IReadOnlyList<ObserverLogDto> Log, IReadOnlyList<int>? Visible = null, int? Explored = null, PileDto? Pile = null);
/// What the band's camp pile holds, rounded as the page shows it.
public sealed record PileDto(double FoodKcal, double FuelKg, double WaterL);
/// An NPC or a herd. Kind: npc or herd. Doing: its activity in words, or "deciding".
/// State: an animal's last choice, by its activity's name. Predator: Fauna.IsPredator. ToX/ToY/CrossingPct: a crossing under way, for the page to draw it moving.
public sealed record ActorDto(int Id, string Kind, string Icon, string Name, int X, int Y, int Count, string Doing, string? State, bool Predator,
    int? ToX = null, int? ToY = null, double? CrossingPct = null);
/// A narrated world event and the tile it happened on. Who: the one it is about, where a band's line names one.
public sealed record ObserverLogDto(int X, int Y, LogDto Line, int? Who = null);

/// A tile as a person standing on it would find it: the place, its story, its fire, the things on it
/// in Verbs.At's words, and who is there. Undiscovered: a pool nobody has found yet.
public sealed record TileDto(int X, int Y, string Place, string Terrain, string? Story, FireDto? Fire, IReadOnlyList<TileFeatureDto> Features,
    IReadOnlyList<ActorDetailDto> Actors);
public sealed record TileFeatureDto(string Kind, string Name, bool Undiscovered);
/// An actor on the tile, and its insides in lines: stats by tier, effects, a herd's state and hunger.
public sealed record ActorDetailDto(int Id, string Name, string Doing, IReadOnlyList<string> Lines);

/// The band's view: its day, its people, the camp pile, where they can be sent, the jobs AskableJobs lets them be set, the
/// last dusk report, and the valley live.
public sealed record BandViewDto(string When, IReadOnlyList<MemberDto> People, IReadOnlyList<GroundDto> Grounds,
    IReadOnlyList<AskableJobDto> Jobs, IReadOnlyList<string> Report, bool Over, ObserverViewDto Live);
/// A job as the leader picks it: Id as a BandJobDto sends it back; Choices, what a build makes, sent back as its Recipe; Amount, the
/// default asked in Unit, none for a job with no amount.
public sealed record AskableJobDto(string Id, string Label, string? Unit, double? Amount, IReadOnlyList<BandChoiceDto> Choices);
/// Id: what a job names; Name: what the leader reads.
public sealed record BandChoiceDto(string Id, string Name);
/// Wants: each stat at Want or above, in words, the most pressing first. X, Y: where they are. Clothing: their
/// clothing's heat store and insulation, as the body view carries the player's. Job: the job they hold, as a BandJobDto would ask
/// it again, and Progress, how far it has come in words; none, free.
public sealed record MemberDto(int Id, string Name, bool Alive, IReadOnlyList<string> Wants, int X, int Y,
    ClothingDto Clothing, BandJobDto? Job = null, string? Progress = null);
public sealed record GroundDto(int X, int Y, string Terrain);
/// A watched day's moment: the valley live, whether it has reached the dusk report and whether the night after it has reached first
/// light; the band's view then holds the report.
public sealed record BandWatchDto(ObserverViewDto Live, bool Dusk, bool FirstLight);
/// Anyone on the map as the player's side panels show the player, and what is on their mind as a sheet's entries. An animal carries
/// no pack.
public sealed record PersonPanelDto(int Id, string Name, IReadOnlyList<VitalDto> Vitals, IReadOnlyList<AlertDto> Alerts, BodyDto Body, PackDto? Pack,
    IReadOnlyList<SheetEntryDto> Mind);
/// A tile clicked on a map, as its menu: the place, unexplored on ground never seen, and its terrain; the viewer's sheet
/// of it, none on ground never seen; and who is there among those the viewer is shown.
public sealed record TileMenuDto(int X, int Y, string Place, string? Terrain, TileSheetDto? Sheet, IReadOnlyList<TileActorDto> Actors);
/// One on the tile, a row of the list: its map icon, its name, what it is doing, and an animal's group as how many it is one of;
/// Panel, what selecting it shows; Opinion, a person's of the player while they stand together.
public sealed record TileActorDto(int Id, string Icon, string Name, string Doing, string? Group, PersonPanelDto Panel, OpinionDto? Opinion = null);
/// Someone followed by id: the menu of the tile they are on now, or, as Lost, why in words they can be followed no longer.
public sealed record FollowDto(int Id, TileMenuDto? Menu, string? Lost);
/// The leader's asks at dawn; anyone not named is let go free.
public sealed record DayDto(IReadOnlyList<BandJobDto> Jobs);
/// Job: an AskableJobDto's Id. Recipe: a build's choice. Amount: how much, in the job's Unit; none, its default.
public sealed record BandJobDto(int Who, string Job, string? Recipe = null, double? Amount = null);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ActDto))]
[JsonSerializable(typeof(NewGameDto))]
[JsonSerializable(typeof(SettlingDto))]
[JsonSerializable(typeof(ViewDto))]
[JsonSerializable(typeof(ObserverStartDto))]
[JsonSerializable(typeof(MapDto))]
[JsonSerializable(typeof(ObserverViewDto))]
[JsonSerializable(typeof(TileDto))]
[JsonSerializable(typeof(BandViewDto))]
[JsonSerializable(typeof(BandChoiceDto))]
[JsonSerializable(typeof(DayDto))]
[JsonSerializable(typeof(BandWatchDto))]
[JsonSerializable(typeof(TileMenuDto))]
[JsonSerializable(typeof(FollowDto))]
public partial class HostJson : JsonSerializerContext;
