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
        _ => throw new ArgumentOutOfRangeException(nameof(a), a, "No icon for this move"),
    };

    /// The icon beside a herd's or a person's activity word, on the map's hover and the tile sheet.
    public static string ActivityIcon(SeenActivity a) => a switch
    {
        SeenActivity.Resting => "ui/moon",
        SeenActivity.Grazing => "ui/foraging",
        SeenActivity.Hunting => "ui/target",
        SeenActivity.Traveling => "ui/follow",
        SeenActivity.Sleeping => "ui/moon",
        SeenActivity.Foraging => "ui/foraging",
        SeenActivity.GatheringFuel => "ui/sticks",
        SeenActivity.CarryingFuel => "ui/fuel",
        SeenActivity.TendingFire => "ui/fire",
        SeenActivity.Cooking => "ui/meat",
        SeenActivity.Butchering => "ui/knife",
        SeenActivity.Eating => "ui/food",
        SeenActivity.Drinking => "ui/water",
        SeenActivity.Fighting => "ui/spear",
        SeenActivity.Making => "ui/project",
        SeenActivity.Building => "construction",
        SeenActivity.Digging => "construction",
        SeenActivity.Packing => "ui/backpack",
        SeenActivity.Stowing => "ui/storage",
        SeenActivity.Dressing => "ui/equip",
        SeenActivity.Washing => "ui/water",
        SeenActivity.Healing => "ui/medicine",
        SeenActivity.Searching => "ui/inspect",
        SeenActivity.Talking => "ui/person",
        _ => throw new ArgumentOutOfRangeException(nameof(a), a, "No icon for this activity"),
    };

    /// How a species' prints are drawn (terrain-core.js PRINTS) and which icon stands for them: the screen's choice, not the Sim's.
    public static string PrintOf(Species s) => s switch
    {
        Species.Human => "boot",
        Species.Wolf or Species.Fox or Species.Hyena or Species.Bear or Species.CaveBear or Species.SaberTooth => "paw",
        Species.Caribou or Species.Megaloceros or Species.Bison or Species.Mammoth => "hoof",
        Species.Hare or Species.GroundSquirrel => "hare",
        Species.Raven or Species.Ptarmigan => "bird",
        _ => throw new ArgumentOutOfRangeException(nameof(s), s, null),
    };

    public static string TrackIcon(Species s) => $"tracks/{PrintOf(s)}";

    /// A narrated line as a journal entry: Sim's words and tone, the page's icon for the event.
    public static LogDto Log(Narrated n) => new(n.Minute, n.Text, n.Tone.ToString().ToLowerInvariant(), Icon(n.Event));

    static string Icon(WorldEvent e) => e switch
    {
        EffectStarted or EffectEnded or BleedingStarted or BleedingStopped or DeprivationStarted or DeprivationEnded => "ui/effects",
        Died => "body",
        Exhausted or FullyRested => "ui/energy",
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
        Scavenged => "carcass",
        TutorialShown => "ui/help",
        TreeFelled => "forest",
        Ate => "ui/food",
        UsedRemedy => "ui/medicine",
        Drank or Washed => "ui/water",
        Butchered => "ui/knife",
        Killed or SmallGameTaken => "carcass",
        SnareChecked c => c.Caught != null ? "carcass" : "ui/inspect",
        EncounterEnded => "ui/target",
        Built => "construction",
        ShelterCollapsed => "shelter",
        Made m => m.Succeeded ? "ui/project" : "ui/cancel",
        ProjectAbandoned => "ui/cancel",
        TransformationFinished { Made: Resource.Water } => "ui/water",
        TransformationFinished => "ui/meat",
        TransformationStopped { Why: TransformationStop.FireOut } => "embers",
        TransformationStopped => "ui/water",
        Gave => "ui/give",
        Answered { Proposal: Proposal.AskForWater or Proposal.AskForFood } => "ui/ask",
        Answered { Proposal: Proposal.ComeWithMe } => "ui/together",
        Answered => "ui/part",
        Asked => "ui/ask",
        GoesFor => "ui/follow",
        _ => throw new ArgumentOutOfRangeException(nameof(e), e.GetType().Name, "Narration tells of it, but it has no icon"),
    };
}
