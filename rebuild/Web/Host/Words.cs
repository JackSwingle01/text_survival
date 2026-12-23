namespace Survival.Web;

/// The page's side of the game's words: which icon a line wears, and the few page-only helpers. The
/// words themselves are Sim's (Names for names, Narration for what happens), shared with the CLI.
static class Words
{
    /// An enum value as the page's renderer names it (terrain-core.js): a code, not a word for the player.
    public static string Code<T>(T value) where T : struct, Enum => value.ToString().ToLowerInvariant();

    /// "QuickStrip" as "quick strip". The fight view's names only (states, range) and the debug panel's: the
    /// combat round is being reworked and its enums with it, so they join Names (names.json) once
    /// they settle. Everything else is named by Names.
    public static string Of(Enum e) =>
        string.Concat(e.ToString().Select((ch, i) => i > 0 && char.IsUpper(ch) ? " " + char.ToLowerInvariant(ch) : char.ToLowerInvariant(ch).ToString()));

    /// The species' icon basename under icons/animals (humans are drawn as people).
    public static string SpeciesIcon(Species s) => s == Species.Human ? "npc/male_0" : "animals/" + s.ToString().ToLowerInvariant();

    /// A fight move's icon on the fight screen's buttons.
    public static string FightIcon(CombatAction a) => a switch
    {
        CombatAction.Wait => "ui/clock",
        CombatAction.Advance => "ui/follow",
        CombatAction.Retreat => "ui/back",
        CombatAction.Attack => "ui/spear",
        CombatAction.Throw or CombatAction.ThrowStone => "ui/throw",
        CombatAction.Shove => "ui/shove",
        CombatAction.Intimidate => "ui/intimidate",
        CombatAction.Flee => "ui/flee",
        CombatAction.CallHelp => "ui/call-help",
        CombatAction.CallRetreat => "ui/call-retreat",
        CombatAction.Move or CombatAction.Turn or CombatAction.PickUp or CombatAction.Chase => "ui/target",
    };

    /// The icon beside what a herd or a person was seen doing, on the map's hover and the tile sheet: by the
    /// step it was on, a predator's wait for food as the hunt it is; with no step, by its activity's own key.
    public static string? ActivityIcon(Sighting s) =>
        s.Step is { } step ? StepIcon(step, s.Goal == GoalKind.Food && Fauna.IsPredator(s.Species))
        : s.Activity is { } save ? ActivityIcon(save) : null;

    internal static string StepIcon(StepVerb step, bool stalking) => step switch
    {
        StepVerb.Wait => stalking ? "ui/target" : "ui/clock",
        StepVerb.Go or StepVerb.Follow => "ui/follow",
        StepVerb.Flee => "ui/flee",
        StepVerb.Pack or StepVerb.PickUp => "ui/backpack",
        StepVerb.TopUp or StepVerb.Fire => "ui/fire",
        StepVerb.Gather => "ui/foraging",
        StepVerb.Butcher => "ui/knife",
        StepVerb.Hunt => "ui/target",
        StepVerb.Explore => "ui/inspect",
        StepVerb.Eat => "ui/food",
        StepVerb.Drink => "ui/water",
        StepVerb.Rest => "ui/moon",
        StepVerb.MakeRoom => "ui/drop",
        StepVerb.Stanch => "ui/medicine",
        StepVerb.InHand => "ui/backpack",
        StepVerb.Work => "ui/clock",
    };

    /// By the activity's save key, as names.json Activity names it.
    public static string ActivityIcon(string save) => save switch
    {
        "wait" or "rest" or "sleep" => "ui/moon",
        "startfire" or "addfuel" or "lighttorch" => "ui/fire",
        "gathercharcoal" or "gather" => "ui/foraging",
        "butcher" => "ui/knife",
        "eat" => "ui/food",
        "drink" or "wash" or "pourout" => "ui/water",
        "useremedy" => "ui/medicine",
        "walkabout" or "searchbody" => "ui/inspect",
        "putdown" or "bury" or "putdowngear" => "ui/storage",
        "pickup" or "pickupgear" or "packtent" or "takeupsnare" => "ui/backpack",
        "repaircache" or "improveshelter" or "digout" or "breakfree" or "burybody" => "construction",
        "wear" or "takeoff" => "ui/equip",
        "fight" => "ui/spear",
        "travel" => "ui/follow",
        "hunt" or "huntsmallgame" or "raidden" or "setsnare" or "checksnare" => "ui/target",
        "make" or "abandon" => "ui/project",
        "puton" or "takefinished" or "takeback" or "stopwork" => "ui/meat",
        "give" or "askfor" or "comewithme" or "goyourownway" or "talk" or "wouldyou" => "ui/person",
        _ => throw new ArgumentOutOfRangeException(nameof(save), save, "No icon for this activity"),
    };

    /// How a species' prints are drawn (terrain-core.js PRINTS) and which icon stands for them: the screen's choice, not the Sim's.
    public static string PrintOf(Species s) => s switch
    {
        Species.Human => "boot",
        Species.Wolf or Species.Fox or Species.Hyena or Species.Bear or Species.CaveBear or Species.SaberTooth => "paw",
        Species.Caribou or Species.Megaloceros or Species.Bison or Species.Mammoth => "hoof",
        Species.Hare or Species.GroundSquirrel => "hare",
        Species.Raven or Species.Ptarmigan => "bird",
    };

    public static string TrackIcon(Species s) => $"tracks/{PrintOf(s)}";

    /// A narrated line as a journal entry: Sim's words and tone, the page's icon for the event.
    public static LogDto Log(Narrated n) => new(n.Minute, n.Text, n.Tone.ToString().ToLowerInvariant(), Icon(n.Event));

    /// A resource's icon where a station shows it, on the sheet and the map. The map draws it as pixel art, so each name
    /// here is shipped in App.csproj.
    public static string ResourceIcon(Resource r) =>
        r is Resource.Hide or Resource.ScrapedHide or Resource.CuredHide or Resource.MammothHide or Resource.ScrapedMammothHide or Resource.CuredMammothHide
            ? "ui/hide"
            : Items.Resources[r].Category switch
            {
                ResourceCategory.Water => "ui/water",
                ResourceCategory.Food => "ui/meat",
                ResourceCategory.Medicine => "ui/medicine",
                ResourceCategory.Fuel => "ui/sticks",
                ResourceCategory.Material => "ui/materials",
            };

    /// A pool's icon where the page names one: the Here row, its dock button and the tile's sheet.
    public static string PoolIcon(PoolDef def) => def switch
    {
        ForagePool => "ui/foraging",
        TreePool => "forest",
        StockPool s when s.Items.Any(i => i.Resource == Resource.Water) => "ui/water",
        StockPool or SmallGameFind => "ui/inspect",
        SmallGameDen => "ui/target",
        ShelterFind => "shelter",
        _ => throw new NotSupportedException($"No icon for a {def.GetType().Name}"),
    };

    static string Icon(WorldEvent e) => e switch
    {
        EffectStarted or EffectEnded or BleedingStarted or BleedingStopped or Frostbitten or DeprivationStarted or DeprivationEnded => "ui/effects",
        FoundRemains { Remains: SignKind.Grave } => "ui/burial",
        Died or FoundRemains => "body",
        Exhausted or FullyRested or SleptLightly => "ui/energy",
        FireLit => "fire",
        FireStartFailed => "ui/fire",
        FuelAdded => "ui/fuel",
        FireBurnedToEmbers or FireDied => "embers",
        Moved => "ui/follow",
        Injured or WoundedEscaped => "ui/blood",
        CrossedThePass or SkillLeveledUp => "ui/confirm",
        Gathered => "ui/foraging",
        Dropped or LeftBehind => "ui/drop",
        PutOnPile or PickedUp => "ui/storage",
        PoolDiscovered => "ui/inspect",
        TutorialShown => "ui/help",
        TreeFelled => "forest",
        Ate => "ui/food",
        UsedRemedy => "ui/medicine",
        Drank or Washed or PouredOut => "ui/water",
        Butchered => "ui/knife",
        Killed or SmallGameTaken => "carcass",
        SnareChecked c => c.Caught != null ? "carcass" : "ui/inspect",
        EncounterEnded => "ui/target",
        Built => "construction",
        ShelterCollapsed => "shelter",
        Made m => m.Succeeded ? "ui/project" : "ui/cancel",
        ProjectAbandoned => "ui/cancel",
        TransformationFinished f => ResourceIcon(f.Made),
        TransformationStopped { Why: TransformationStop.FireOut } => "embers",
        TransformationStopped => "ui/water",
        Gave => "ui/give",
        TalkEnded => "ui/together",
        Answered { Proposal: Proposal.AskForWater or Proposal.AskForFood } => "ui/ask",
        Answered { Proposal: Proposal.ComeWithMe } => "ui/together",
        Answered { Proposal: Proposal.WouldYou } => "ui/gear",
        Answered => "ui/part",
        Asked => "ui/ask",
        GoesFor => "ui/follow",
        GoalMet => "ui/gear",
        _ => throw new ArgumentOutOfRangeException(nameof(e), e.GetType().Name, "Narration tells of it, but it has no icon"),
    };
}
