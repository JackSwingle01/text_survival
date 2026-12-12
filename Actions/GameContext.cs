using text_survival.Actors.Animals;
using text_survival.Actors.Animals.Behaviors;
using text_survival.Actors.Player;
using text_survival.Actions.Expeditions;
using text_survival.Actions.Events;
using text_survival.Actions.Tensions;
using text_survival.Bodies;
using text_survival.Combat;
using text_survival.Discovery;
using text_survival.Environments;
using text_survival.Environments.Grid;
using text_survival.Environments.Factories;
using text_survival.Environments.Features;
using text_survival.Items;
using text_survival.UI;
using text_survival.Actors;

namespace text_survival.Actions;

public class GameContext(Player player, Location camp, Weather weather)
{
    public Player player { get; set; } = player;

    private IGameUi? _ui;

    /// <summary>
    /// How game logic reaches the player. Set once, before the game task starts.
    /// The simulation tick below <see cref="UpdateInternal"/> must never touch it.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IGameUi Ui
    {
        get => _ui ?? throw new InvalidOperationException("GameContext.Ui was read before a UI was attached.");
        set => _ui = value;
    }

    /// <summary>
    /// Things the simulation needs to tell the player. The tick queues them; game logic
    /// drains them between actions, so nothing below the tick opens a dialog.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Queue<Notice> Notices { get; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public Location CurrentLocation => player.CurrentLocation;
    public Location Camp { get; set; } = camp;
    public bool IsAtCamp => CurrentLocation == Camp;

    // Web session identifier for this game instance
    public string? SessionId { get; set; }
    public NarrativeLog Log { get; set; } = new();

    // Player's carried inventory - references player.Inventory
    public Inventory Inventory => player.Inventory!;

    public Weather Weather { get; init; } = weather;
    // The map's weather isn't saved: a loaded game gets it here, from the context's own.
    public GameMap? Map
    {
        get => _map;
        set
        {
            _map = value;
            if (_map != null) _map.Weather = Weather;
        }
    }
    private GameMap? _map;

    /// <summary>
    /// A walk between two tiles, in progress. Rendering reads it to place the player
    /// sprite and the camera; the run is the single clock both derive from.
    /// </summary>
    public class ActiveTravelState
    {
        public required Location Destination { get; init; }
        public required Location Origin { get; init; }
        public required GridPosition OriginPosition { get; init; }
        public required TimedRun Run { get; init; }
        public bool FirstVisit { get; init; }

        // Completion info for injury checks
        public bool OriginQuickTravel { get; init; }
        public bool DestQuickTravel { get; init; }
        public double OriginInjuryRisk { get; init; }
        public double DestInjuryRisk { get; init; }
    }

    /// <summary>
    /// Active travel in progress. Null whenever the player is standing still.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ActiveTravelState? ActiveTravel { get; set; }

    /// <summary>
    /// The most impaired "Moving" capacity the slow-travel warning has already flagged.
    /// Lets the warning fire once per worsening injury instead of every single tile;
    /// resets when Moving recovers above the warning threshold.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double? WarnedSlowMoving { get; set; }

    /// <summary>
    /// The hazard pace ("quick"/"careful") last chosen - by a tile-popup click or a WASD
    /// prompt - and the risk level it covered. Reused for consecutive hazardous segments
    /// so WASD travel isn't re-prompted every tile of the same stretch; cleared once
    /// travel passes through non-hazardous terrain, and re-asked if risk rises above
    /// what was accepted.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? LastHazardChoice { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public double LastHazardRiskAccepted { get; set; }

    /// <summary>
    /// Active combat scenario. When set, the UI switches from world grid to combat grid.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public CombatScenario? ActiveCombat { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public List<CombatScenario> BackgroundCombats
    {
        get
        {
            if (_savedEncounters != null)
            {
                _backgroundCombats = _savedEncounters.Select(s => s.Restore()).ToList();
                _savedEncounters = null;
            }
            return _backgroundCombats;
        }
    }
    private List<CombatScenario> _backgroundCombats = [];
    private List<EncounterState>? _savedEncounters;
    public List<EncounterState> BackgroundEncounterStates
    {
        get => BackgroundCombats.Select(EncounterState.Capture).ToList();
        set => _savedEncounters = value;
    }

    public static DateTime StartTime => new DateTime(2025, 7, 1, 9, 0, 0);

    /// <summary>
    /// Days of world simulated before the player's first turn. Long enough for herd
    /// traffic to wear trails in - thresholds are 5/14/35 wear and linear in head count,
    /// so a dozen caribou reach Path in ~8 days and Trail in ~19. Everything else a
    /// settling pass leaves behind - footprints, carcasses, grazed forage - decays or
    /// regrows before day 0, so a longer pass would simulate state the player never sees.
    /// </summary>
    private const int SettleDays = 30;
    private const int MinutesPerDay = 24 * 60;
    public int DaysSurvived => (int)(GameTime - StartTime).TotalDays;
    /// <summary>Calendar day of the run, starting at 1; rolls over at midnight, not at the start hour.</summary>
    public int DayNumber => (GameTime.Date - StartTime.Date).Days + 1;

    // Tension system for tracking building threats/opportunities
    public TensionRegistry Tensions { get; set; } = new();
    public List<PredatorObservation> PredatorObservations { get; set; } = [];

    // Event queue for intentional triggers (tension changes, weather transitions, thresholds)
    [System.Text.Json.Serialization.JsonIgnore]
    public EventQueue EventQueue { get; } = new();

    /// <summary>
    /// Process all queued events immediately, returning the last result.
    /// Use sparingly - only for cases that need the result immediately (e.g., edge events with abort semantics).
    /// Most events should just queue and let the main loop handle them.
    /// </summary>
    public async Task<EventResult?> ProcessQueuedEvents()
    {
        EventResult? lastResult = null;
        while (EventQueue.TryDequeue(out var evt) && evt != null)
        {
            lastResult = await GameEventRegistry.HandleEvent(this, evt);
            if (!player.IsAlive) break;
        }
        return lastResult;
    }

    // Persistent herds in the world
    public List<Herd> Herds { get; set; } = new();
    public List<NPC> NPCs { get; set; } = new();
    public List<NPC> GetNPCsAt(GridPosition pos)
    {
        if (Map == null) return [];
        return NPCs.Where(n => Map.GetPosition(n.CurrentLocation) == pos).ToList();
    }

    // Unified actor tracking - enables combat detection across all actor types
    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<Actor> AllActors
    {
        get
        {
            yield return player;
            foreach (var npc in NPCs)
                yield return npc;
            foreach (var animal in Herds.AllAnimals())
                yield return animal;
        }
    }

    public GridPosition? GetActorPosition(Actor actor)
    {
        if (actor == player)
            return Map?.CurrentPosition;

        if (actor is NPC npc)
            return Map?.GetPosition(npc.CurrentLocation);

        if (actor is Animal animal)
            return Herds.ContainingAnimal(animal)?.Position;

        return null;
    }

    public List<Actor> GetActorsAt(GridPosition pos)
    {
        return AllActors.Where(a => GetActorPosition(a) == pos).ToList();
    }

    public ActivityType CurrentActivity { get; private set; } = ActivityType.Idle;

    [System.Text.Json.Serialization.JsonIgnore]
    public (double Energy, double Calories, double Hydration, double Temp)? StatsBeforeWork { get; set; }

    private EncounterConfig? _pendingEncounter;

    public void QueueEncounter(EncounterConfig config)
    {
        if (_pendingEncounter != null || ActiveCombat != null) return;
        if (config.AnimalType.IsPredator())
        {
            var herd = config.Animal == null ? null : Herds.ContainingAnimal(config.Animal);
            if (herd?.AnimalType != config.AnimalType || !PredatorInteractions.WithinReach(this, herd) ||
                TotalMinutesElapsed - herd.LastCombatMinutes < 30) return;
            var animal = config.Animal ?? herd.Members.FirstOrDefault(a => a.IsAlive);
            if (animal?.IsAlive != true || CompanionCombat.Owns(this, animal)) return;
            config = config with { Animal = animal, InitialBoldness = herd.BoldnessToward(player, this, config.IsDefending) };
        }
        _pendingEncounter = config;
    }
    public bool HasPendingEncounter => _pendingEncounter != null;

    public async Task HandlePendingEncounter()
    {
        if (_pendingEncounter == null)
            return;

        if (_pendingEncounter.AnimalType.IsPredator())
        {
            var source = _pendingEncounter.Animal == null ? null : Herds.ContainingAnimal(_pendingEncounter.Animal);
            if (_pendingEncounter.Animal?.IsAlive != true || CompanionCombat.Owns(this, _pendingEncounter.Animal) || !PredatorInteractions.WithinReach(this, source) ||
                (_pendingEncounter.RequiresPursuit && (source!.Pursuit?.Target != player || source.Fear >= 0.6)))
            {
                _pendingEncounter = null;
                return;
            }
        }
        var config = _pendingEncounter;
        _pendingEncounter = null;

        if (config.AnimalType.IsPredator())
        {
            var herd = config.Animal == null ? null : Herds.ContainingAnimal(config.Animal);
            if (config.Animal?.IsAlive != true || !PredatorInteractions.WithinReach(this, herd)) return;
            herd!.LastCombatMinutes = TotalMinutesElapsed;
            herd.Pursuit = null;
        }
        // Predator combat always uses a member of the existing world population.
        var map = Map ?? throw new InvalidOperationException("Cannot start an encounter before the map is initialized.");
        var predator = config.Animal ?? AnimalFactory.FromType(config.AnimalType, CurrentLocation, map)
            ?? throw new InvalidOperationException($"No animal for encounter type {config.AnimalType}");

        await CombatOrchestrator.RunEncounter(this, predator, (int)config.InitialDistance, config.InitialBoldness, config.Opening);
        LastEventAborted = true;  // Encounters abort the current action
    }

    public bool IsHandlingEvent { get; set; } = false;
    public bool EventOccurredLastUpdate { get; private set; } = false;
    public bool LastEventAborted { get; private set; } = false;

    // Saved with the game, so a one-time message or windfall stays one-time across loads.
    public HashSet<string> ShownTutorials { get; set; } = new();

    // Discovery Log - tracks player discoveries for progression display
    public DiscoveryLog Discoveries { get; set; } = new();

    public void ShowTutorialOnce(string message)
    {
        if (ShownTutorials.Contains(message))
            return;

        ShownTutorials.Add(message);
        GameDisplay.AddNarrative(this, message);
    }

    public bool TryShowTutorial(string key)
    {
        if (ShownTutorials.Contains(key))
            return false;

        ShownTutorials.Add(key);
        return true;
    }

    public void RecordLocationDiscovery(string locationName)
    {
        if (Discoveries.DiscoverLocation(locationName))
            GameDisplay.AddDiscovery(this, $"New discovery: {locationName}");
    }

    public void RecordAnimalEncounter(AnimalType animalType)
    {
        if (Discoveries.EncounterAnimal(animalType))
            GameDisplay.AddDiscovery(this, $"New discovery: {animalType.DisplayName()}");
    }

    public void RecordFoodEaten(string foodName)
    {
        if (Discoveries.EatFood(foodName))
            GameDisplay.AddDiscovery(this, $"New discovery: {foodName}");
    }

    public void RecordMedicineUsed(string medicineName)
    {
        if (Discoveries.UseMedicine(medicineName))
            GameDisplay.AddDiscovery(this, $"New discovery: {medicineName}");
    }

    public bool RecordItemCrafted(string itemName)
    {
        bool isNew = Discoveries.CraftItem(itemName);
        if (isNew)
            GameDisplay.AddDiscovery(this, $"New discovery: {itemName}");
        return isNew;
    }

    /// <summary>
    /// Discover resources from an inventory and return newly unlocked recipes.
    /// Called when items enter player inventory to enable recipe discovery progression.
    /// </summary>
    public List<Crafting.CraftOption> DiscoverResources(Inventory source)
    {
        var crafting = new Crafting.NeedCraftingSystem();
        var newResources = new List<Resource>();
        var unlockedRecipes = new List<Crafting.CraftOption>();

        // Discover each resource type in the source inventory
        foreach (var resourceType in source.GetResourceTypes())
        {
            if (Discoveries.DiscoverResource(resourceType))
            {
                newResources.Add(resourceType);

                // Find recipes this resource unlocks
                var unlocked = crafting.GetRecipesUnlockedBy(resourceType, Discoveries);
                foreach (var recipe in unlocked)
                {
                    if (!unlockedRecipes.Contains(recipe))
                        unlockedRecipes.Add(recipe);
                }
            }
        }

        return unlockedRecipes;
    }

    // Parameterless constructor for JSON deserialization
    [System.Text.Json.Serialization.JsonConstructor]
    public GameContext() : this(null!, null!, null!) { }

    /// <summary>
    /// Start a new game. Pass <paramref name="seed"/> for a reproducible world and RNG
    /// sequence (tests, the NPC simulation harness); omit it for normal gameplay.
    /// </summary>
    public static GameContext CreateNewGame(int? seed = null)
    {
        if (seed.HasValue)
            Utils.Seed(seed.Value);

        // Clear event cooldowns for fresh game
        GameEventRegistry.ClearTriggerTimes();
        Weather weather = new Weather(-10, StartTime.AddDays(-SettleDays));

        // Generate the west-to-east valley world with an eastern mountain crossing.
        var worldGen = new GridWorldGenerator();

        var (map, camp) = worldGen.Generate(weather, seed);

        // Add campfire (unlit - player must start it)
        HeatSourceFeature campfire = new HeatSourceFeature();
        campfire.AddFuel(2, FuelType.Kindling);
        camp.Features.Add(campfire);

        camp.Features.Add(CacheFeature.CreateCampCache());

        var player = new Player();
        player.CurrentLocation = camp;
        player.Map = map;

        GameContext ctx = new GameContext(player, camp, weather);
        ctx.Map = map;

        // Initialize starting resource knowledge for recipe discovery
        ctx.Discoveries.InitializeStartingKnowledge();

        HerdPopulator.Populate(ctx.Herds, map!, seed);

        ctx.GameTime = StartTime.AddDays(-SettleDays);
        Settle(ctx);

        var startingAlly = NPCFactory.SpawnNearCamp(map, camp);
        if (startingAlly != null) ctx.NPCs.Add(startingAlly);
        ctx.NPCs.AddRange(NPCFactory.PopulateGroups(map, camp, seed));

        ctx.Inventory.Equip(Gear.WornFurChestWrap());
        ctx.Inventory.Equip(Gear.FurLegWraps(durability: 60));
        ctx.Inventory.Equip(Gear.WornHideBoots());
        ctx.Inventory.Equip(Gear.HideHandwraps());

        ctx.Inventory.Tools.Add(Gear.HandDrill());
        ctx.Inventory.Add(Resource.Stick, 0.3);
        ctx.Inventory.Add(Resource.Stick, 0.25);
        ctx.Inventory.Add(Resource.Stick, 0.35);
        // 4 pieces of tinder for ~4 fire-starting attempts (was 2)
        ctx.Inventory.Add(Resource.Tinder, 0.05);
        ctx.Inventory.Add(Resource.Tinder, 0.04);
        ctx.Inventory.Add(Resource.Tinder, 0.05);
        ctx.Inventory.Add(Resource.Tinder, 0.04);

        // The goal, shown once before survival pressure hits.
        ctx.Notices.Enqueue(new Notice("A Break in the Clouds",
            "Through a break in the clouds, the mountain pass is visible. Snow-choked. Impossible. " +
            "But beyond it: your people. Your life.\n\n" +
            "When the pass clears in midsummer, or when you're strong enough to try it early, you'll be ready.\n\n" +
            "First: survive. Then: prepare. Then: climb."));

        return ctx;
    }

    /// <summary>
    /// Run the world forward before the player's first turn, so day 1 opens on ground that
    /// has already been walked. Ends with <see cref="GameTime"/> exactly on
    /// <see cref="StartTime"/>.
    ///
    /// Only herds and the ground run: the player does not exist yet, NPCs would have to
    /// survive thirty days of autonomy to reach day 0, and the event/tension machinery has
    /// nobody to talk to. Herd results are discarded, so an <c>EncounterRequest</c> raised
    /// against the camp tile can never become a real encounter.
    /// </summary>
    private static void Settle(GameContext ctx)
    {
        // Measured knee. TryPatrolTerritory completes at most one crossing per call and
        // Weather.Update advances at most one front, so a coarse tick silently costs trail
        // wear - the whole point of the pass. At 90+ minutes the network loses a fifth of
        // its edges; at 30 it costs twice as long for five percent more. Shortening the
        // pass instead is worse than coarsening the tick: wear is an equilibrium between
        // daily traffic and daily decay, so it needs the days more than the resolution.
        const int TickMinutes = 60;

        for (int day = 0; day < SettleDays; day++)
        {
            for (int tick = 0; tick < MinutesPerDay / TickMinutes; tick++)
            {
                ctx.GameTime = ctx.GameTime.AddMinutes(TickMinutes);
                ctx.Weather.Update(ctx.GameTime);
                ctx.Map!.AdvanceGround(TickMinutes, ctx.Weather);
                ctx.UpdateHerds(TickMinutes);
            }

            // Grazing has to recover or the herds strip their own territories bare over a
            // month. Only forage needs it: a full Location.Update would also run ground
            // surface physics on all nine thousand tiles, which costs seconds to produce
            // snowpack history the player never sees - the ground the player walks on is
            // whatever day 1's weather makes of it.
            foreach (var pos in ctx.Herds.SelectMany(h => h.HomeTerritory).Distinct())
                ctx.Map!.GetLocationAt(pos)?.GetFeature<ForageFeature>()?.Update(MinutesPerDay);
        }
    }

    /// <summary>
    /// Show everything the simulation queued for the player. Game logic calls this
    /// between actions and on arrival somewhere new.
    /// </summary>
    public async Task ShowNotices()
    {
        while (Notices.Count > 0)
        {
            var notice = Notices.Dequeue();
            await Ui.ShowMessage(notice.Title, notice.Text);
        }
    }

    public bool Check(EventCondition condition) => ConditionChecker.Check(this, condition);

    public void EstablishCamp(Location location)
    {
        // Only show message if actually changing camp location
        bool isNewCamp = Camp != location;

        Camp = location;

        if (isNewCamp)
            GameDisplay.AddSuccess(this, $"You've established camp at {location.Name}.");
    }

    public DateTime GameTime { get; set; } = StartTime; // Full date/time for resource respawn tracking

    /// <summary>Total minutes elapsed since game start (for cooldown comparisons).</summary>
    public int TotalMinutesElapsed => (int)(GameTime - StartTime).TotalMinutes;

    /// <summary>
    /// Advance the simulation, stopping early if an event fires. Awaits the player only
    /// when handling that event - the tick itself stays synchronous.
    /// </summary>
    public async Task<int> Update(int targetMinutes, ActivityType activity)
    {
        EventOccurredLastUpdate = false;
        LastEventAborted = false;
        CurrentActivity = activity;
        var config = ActivityConfig.Get(activity);

        // Snapshot effect severities ONCE before all updates for trend tracking
        player.EffectRegistry.SnapshotAllSeverities();

        int elapsed = 0;
        GameEvent? evt = null;

        while (elapsed < targetMinutes && player.IsAlive)
        {
            elapsed++;

            // Update survival/zone/tensions (always runs, may queue intentional events)
            UpdateInternal(1);
            if (HasPendingEncounter)
            {
                EventOccurredLastUpdate = true;
                LastEventAborted = true;
                break;
            }

            if (activity != ActivityType.Sleeping && ActiveCombat == null && !IsHandlingEvent)
                await DeliverCompanionRequest();

            // Check for event (only if activity allows events AND not already handling an event)
            if (config.EventMultiplier > 0 && !IsHandlingEvent)
            {
                // Traveling: an event mid-stride would mean asking whether to finish the
                // step. It waits in the queue until the player arrives.
                if (ActiveTravel != null)
                {
                    EventQueue.Enqueue(GameEventRegistry.GetEventOnTick(this, config.EventMultiplier));
                    continue;
                }

                // First: check event queue (intentional triggers take precedence).
                // A sleeper isn't there to answer them - they keep until morning.
                if (activity != ActivityType.Sleeping && EventQueue.TryDequeue(out evt) && evt != null)
                    break;

                // Second: random event roll (only if queue was empty)
                evt = GameEventRegistry.GetEventOnTick(this, config.EventMultiplier);
                if (evt != null)
                    break;
            }
        }

        if (!player.IsAlive)
            return elapsed;

        if (evt is not null)
        {
            EventOccurredLastUpdate = true;
            var result = await GameEventRegistry.HandleEvent(this, evt);
            LastEventAborted = result.AbortsAction;
        }

        // Clear visibility reveal flag after event check (transient state, resets each update)
        if (Map != null)
            Map.RevealedNewLocations = false;

        // Tutorial: fuel warning in the last hours of daylight on Day 1. It is about the camp
        // fire, not whatever tile the player happens to be standing on.
        int sunsetHour = Weather.GetSunsetHour();
        if (DaysSurvived == 0 && GameTime.Hour >= sunsetHour - 3 && GameTime.Hour < sunsetHour)
        {
            var fire = Camp.GetFeature<HeatSourceFeature>();
            double fuelKg = fire != null ? fire.TotalMassKg : 0;

            if (fuelKg < 6.0 && TryShowTutorial("afternoon_fuel_warning"))
            {
                GameDisplay.AddWarning(this, "The sun is getting low. Your fire won't last the night.");
                GameDisplay.AddWarning(this, "Gather fuel while there's still light.");
            }
        }

        return elapsed;
    }

    /// <summary>
    /// Update game time without checking for events.
    /// Used during event outcome processing to animate time costs.
    /// </summary>
    public void UpdateWithoutEvents(int minutes, ActivityType activity)
    {
        CurrentActivity = activity;

        // Minute boundaries keep observation, social deadlines and encounter rounds aligned
        // with world time, regardless of the size of the caller's requested advance.
        for (int elapsed = 0; elapsed < minutes; elapsed++)
            UpdateInternal(1);
    }

    private void UpdateInternal(int minutes)
    {
        Handlers.TorchHandler.UpdateTorchBurnTime(this, minutes, CurrentLocation.GetFeature<HeatSourceFeature>());

        UpdateEmberCarriers(minutes);

        UpdateWaterproofing(minutes);

        var context = SurvivalContext.GetSurvivalContext(player, Inventory, CurrentActivity, GetTimeOfDay());
        player.Update(minutes, context);

        // Warn on survival threshold crossings
        foreach (var thresholdChange in player.Body.CheckThresholds())
            ThresholdWarnings.Apply(thresholdChange, this);

        // Update zone weather and all named locations (terrain-only don't need updates)
        Weather.Update(GameTime);

        if (Map != null)
        {
            // Refresh sight while stationary too, when weather or the body changes.
            // Keep travel discoveries pending until the event check consumes them.
            bool hadRevealedLocations = Map.RevealedNewLocations;
            Map.UpdateVisibility(player.GetCapacities().Sight);
            Map.RevealedNewLocations |= hadRevealedLocations;
        }

        if (Weather.WeatherJustChanged)
        {
            GameDisplay.AddWarning(this, WeatherSummary());

            // Queue weather transition event
            var weatherEvent = WeatherEventFactory.OnWeatherChange(
                Weather.PreviousCondition,
                Weather.CurrentCondition,
                this);
            EventQueue.Enqueue(weatherEvent);

            // Special case: Calm Before The Storm (Prolonged Blizzard front)
            if (Weather.CurrentFront?.Type == FrontType.ProlongedBlizzard &&
                Weather.CurrentFront.CurrentStateIndex == 0)
            {
                Notices.Enqueue(WeatherEventFactory.CalmBeforeStormNotice);
            }
        }

        // The whole map, not just the named tiles. Footprints and trail wear age here too.
        if (Map != null)
            Map.AdvanceWorld(minutes, Weather, CurrentLocation);
        else
            CurrentLocation.Update(minutes);

        // Update tensions and queue events for stage transitions
        foreach (var tensionChange in Tensions.Update(minutes, IsAtCamp))
        {
            var tensionEvent = TensionEventFactory.ForStageChange(tensionChange, this);
            EventQueue.Enqueue(tensionEvent);
        }

        var herdResults = UpdateHerds(minutes);
        PredatorInteractions.Observe(this);
        foreach (var result in herdResults)
        {
            if (result.NarrativeMessage != null)
            {
                GameDisplay.AddNarrative(this, result.NarrativeMessage);
            }

            if (result.EncounterRequest != null && _pendingEncounter == null)
            {
                var encounterHerd = result.EncounterRequest.Herd;
                var predator = encounterHerd.GetRandomMember();
                if (predator != null)
                {
                    QueueEncounter(new EncounterConfig(
                        encounterHerd.AnimalType,
                        InitialDistance: result.EncounterRequest.IsDefendingKill ? 10 : 20,
                        InitialBoldness: encounterHerd.BoldnessToward(player, this, result.EncounterRequest.IsDefendingKill),
                        Animal: predator,
                        RequiresPursuit: encounterHerd.Pursuit?.Target == player,
                        IsDefending: result.EncounterRequest.IsDefendingKill,
                        Opening: result.EncounterRequest.IsDefendingKill ? EncounterOpening.CloseEncounter : EncounterOpening.Approach
                    ));
                }
            }
        }

        for (int i = 0; i < minutes; i++)
        {
            CompanionCombat.JoinArrivals(this);
            // Update relationship memories for actors sharing locations
            UpdateTimeTogetherRelationships();

            foreach (NPC npc in NPCs.ToList())
            {
                var npcContext = SurvivalContext.GetSurvivalContext(npc, npc.Inventory, (CompanionCombat.Owns(this, npc) ? ActivityType.Fighting : npc.CurrentAction?.ActivityType ?? ActivityType.Idle), GetTimeOfDay());
                npc.Update(1, npcContext, Herds, NPCs, this);
                if (npc.Social.PendingNeed is { Recipient: NPC recipient } request)
                {
                    var resource = request.IsDeparture ? null : CompanionInteractions.UsefulResource(recipient, request.Need);
                    if (resource != null) CompanionInteractions.RequestResource(npc, recipient, resource.Value, 0.5, TotalMinutesElapsed);
                    CompanionInteractions.Reply(npc, recipient, NeedReply.LetGo, TotalMinutesElapsed, request.Id);
                }
            }
            foreach (var actor in CompanionCombat.Encounters(this).SelectMany(s => s.Units).Select(u => u.actor).Distinct()
                .Where(a => a is not NPC && a != player))
                actor.Update(1, SurvivalContext.GetSurvivalContext(actor, actor.Inventory, ActivityType.Fighting, GetTimeOfDay()));
            CompanionCombat.TickBackground(this);
        }

        var deadNPCs = NPCs.Where(npc => !npc.IsAlive).ToList();
        foreach (var npc in deadNPCs)
        {
            var cause = NPCBodyFeature.DetermineDeathCause(npc);
            var body = new NPCBodyFeature(npc.Name, cause, GameTime, npc.Inventory);
            npc.CurrentLocation.AddFeature(body);

            // If player is present, witness the death immediately
            if (npc.CurrentLocation == CurrentLocation)
            {
                body.IsDiscovered = true;
                Notices.Enqueue(new Notice(body.NPCName, $"{body.NPCName} collapses. {body.DeathCause}"));
            }
            // Otherwise, they'll discover it when they return to this tile
        }
        NPCs.RemoveAll(npc => !npc.IsAlive);

        var undiscoveredBody = CurrentLocation.GetFeature<NPCBodyFeature>();
        if (undiscoveredBody != null && !undiscoveredBody.IsDiscovered)
        {
            undiscoveredBody.IsDiscovered = true;
            Notices.Enqueue(new Notice(undiscoveredBody.NPCName, undiscoveredBody.DeathDiscoveryText()));
        }

        // DeadlyCold auto-resolves when player reaches fire
        if (Tensions.HasTension("DeadlyCold") && Check(EventCondition.NearFire))
        {
            Tensions.ResolveTension("DeadlyCold");
            GameDisplay.AddNarrative(this, "The fire's warmth washes over you. You're going to be okay.");
        }

        GameTime = GameTime.AddMinutes(minutes);

        var logs = player?.GetFlushLogs();
        if (logs is not null && logs.Count != 0)
            GameDisplay.AddNarrative(this, logs);
    }

    private void UpdateEmberCarriers(int minutes)
    {
        var litCarriers = Inventory.Tools
            .Where(t => t.IsEmberCarrier && t.IsEmberLit)
            .ToList();

        if (litCarriers.Count == 0) return;

        // Check player wetness - embers extinguish if too wet
        double wetness = player.EffectRegistry.GetEffectsByKind("Wet").FirstOrDefault()?.Severity ?? 0;

        foreach (var carrier in litCarriers)
        {
            if (wetness > 0.5)
            {
                carrier.EmberBurnHoursRemaining = 0;
                GameDisplay.AddWarning(this, $"Your {carrier.Name} hisses and goes out. Too wet to keep smoldering.");
            }
            else
            {
                // Tick down burn time (minutes to hours conversion)
                carrier.EmberBurnHoursRemaining -= minutes / 60.0;
                if (carrier.EmberBurnHoursRemaining <= 0)
                {
                    carrier.EmberBurnHoursRemaining = 0;
                    GameDisplay.AddWarning(this, $"Your {carrier.Name} has burned out.");
                }
            }
        }
    }

    internal List<HerdUpdateResult> UpdateHerds(int minutes)
    {
        var results = new List<HerdUpdateResult>();

        foreach (var herd in Herds.ToList())
        {
            if (herd.IsEmpty)
            {
                Herds.Remove(herd);
                continue;
            }

            if (herd.Members.Any(a => CompanionCombat.Owns(this, a))) continue;
            var result = herd.Update(minutes, this);

            if (result.EncounterRequest != null || result.NarrativeMessage != null)
            {
                results.Add(result);
            }
        }

        Herds.RemoveAll(h => h.IsEmpty);

        return results;
    }

    private void UpdateWaterproofing(int minutes)
    {
        bool isPrecipitating = Weather.CurrentCondition is
            Weather.WeatherCondition.Rainy or
            Weather.WeatherCondition.Stormy or
            Weather.WeatherCondition.LightSnow or
            Weather.WeatherCondition.Blizzard;

        if (!isPrecipitating) return;

        // Check overhead cover - no degradation if fully covered
        double exposure = 1 - CurrentLocation.OverheadCoverLevel;
        if (exposure <= 0) return;

        foreach (var slot in Inventory.Equipment.Keys)
        {
            var gear = Inventory.GetEquipment(slot);
            if (gear == null || !gear.IsResinTreated) continue;

            int oldDurability = gear.ResinTreatmentDurability;
            for (int i = 0; i < minutes; i++)
                gear.TickResinTreatment();

            if (oldDurability > 12 && gear.ResinTreatmentDurability <= 12)
                GameDisplay.AddWarning(this, $"Your {gear.Name} resin treatment is wearing thin.");
            if (oldDurability > 0 && gear.ResinTreatmentDurability == 0)
                GameDisplay.AddWarning(this, $"The resin treatment on your {gear.Name} has worn off.");
        }
    }

    /// <summary>
    /// Groups actors by location and updates relationship memories for time spent together.
    /// Called per-minute during the simulation loop.
    /// </summary>
    private async Task DeliverCompanionRequest()
    {
        var npc = NPCs.FirstOrDefault(n => n.Social.PendingNeed?.Recipient == player &&
            CompanionInteractions.CanTalk(n, player) && TotalMinutesElapsed < n.Social.PendingNeed.ExpiresAtMinute);
        if (npc?.Social.PendingNeed is not { } pending) return;
        var choices = new List<(string id, string label)> { ("go", pending.IsDeparture ? "Let them go their own way" : "Let them take care of it") };
        if (!pending.IsDeparture && CompanionInteractions.UsefulResource(player, pending.Need) != null)
            choices.Add(("give", "Give them supplies"));
        choices.Add(("stay", "Ask them to stay a little longer (may strain the relationship)"));
        string prompt = pending.IsDeparture ? $"{npc.Name} no longer wants to travel with you." : $"{npc.Name} needs to leave to take care of {pending.Need.ToString().ToLower()}.";
        string choice = await Ui.Choose(prompt, choices);
        string result = CompanionInteractions.Reply(npc, player, choice == "give" ? NeedReply.GiveResource :
            choice == "stay" ? NeedReply.AskToStay : NeedReply.LetGo, TotalMinutesElapsed, pending.Id);
        GameDisplay.AddNarrative(this, result);
    }

    private void UpdateTimeTogetherRelationships()
    {
        if (Map == null) return;

        // Group NPCs by their current location
        var npcsByLocation = NPCs.GroupBy(n => n.CurrentLocation);

        foreach (var group in npcsByLocation)
        {
            var actorsHere = group.Cast<Actor>().ToList();

            // Add player to the group if they're at the same location
            if (group.Key == CurrentLocation)
                actorsHere.Add(player);

            // Only process if multiple actors are present
            if (actorsHere.Count > 1)
                RelationshipEvents.TimeTogether(actorsHere);
        }
    }

    private string WeatherSummary()
    {
        string precipitation = Weather.PrecipitationPct > 0
            ? $"{Weather.PrecipitationPct:P0} precipitation"
            : "clear skies";
        return $"The weather turns: {Weather.CurrentCondition}, {Weather.TemperatureInFahrenheit:F0}°F, {precipitation}.";
    }

    public enum TimeOfDay
    {
        Night,
        Dawn,
        Morning,
        Noon,
        Afternoon,
        Evening,
        Dusk
    }

    public TimeOfDay GetTimeOfDay()
    {
        return GameTime.Hour switch
        {
            < 5 => TimeOfDay.Night,
            < 6 => TimeOfDay.Dawn,
            < 11 => TimeOfDay.Morning,
            < 13 => TimeOfDay.Noon,
            < 17 => TimeOfDay.Afternoon,
            < 20 => TimeOfDay.Evening,
            < 21 => TimeOfDay.Dusk,
            _ => TimeOfDay.Night
        };
    }

}
