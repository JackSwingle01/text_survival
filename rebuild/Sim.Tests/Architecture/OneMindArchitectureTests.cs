using System.Reflection;
using System.Text.RegularExpressions;
using Survival;

namespace Survival.Tests;

/// One mind for every agent: the rules that hold it.
/// Each test names its rule; a person and an animal are driven through the same situations where the rule is behaviour.
public class OneMindArchitectureTests
{
    static string Code(string file) => CommentHygieneTests.CodeOnly(File.ReadAllText(file));

    static string Name(string file) => Path.GetFileName(file);

    // ---- one mind ----

    /// One mind type: every agent's Mind is the one sealed record, and no other type is a mind. What differs between agents
    /// is in the body, the memory behind IMemory and the company, never in a kind of mind.
    [Fact]
    public void EveryAgent_HasTheOneMindType()
    {
        Assert.True(typeof(Mind).IsSealed);
        var minds = typeof(Mind).Assembly.GetTypes().Where(t => t.Name.EndsWith("Mind", StringComparison.Ordinal) && !t.IsNested).Select(t => t.Name);
        Assert.Equal(["Mind"], minds);
        // No herd-mind state, no territory, and no way of deciding per behaviour: roles gate rules, they do not switch minds.
        Assert.Null(typeof(Mind).Assembly.GetType("Survival.HerdState"));
        Assert.DoesNotContain(typeof(Mind).GetProperties().Select(p => p.Name), f => f is "State" or "StateSinceMinute" || f.Contains("Territory"));
        foreach (var file in MindsFiles()) Assert.DoesNotMatch(new Regex(@"BehaviorOf\([^)]*\)\s*switch|SpeciesBehavior\.\w+\s*=>"), Code(file));
        // Every goal's sources are weighed through the one shared planner.
        foreach (var file in new[] { "Food.cs", "Water.cs", "Rest.cs", "Wash.cs" }) Assert.Matches(@"Planner\.Choose\(", Code(ArchitectureTests.SimFile(file)));
    }

    /// The decide's files, Fauna's partials and the one decide's entry.
    static IEnumerable<string> MindsFiles() => ArchitectureTests.DecidingFiles()
        .Concat(ArchitectureTests.SimFiles().Where(f => Name(f) is "Fauna.cs" or "Forecasts.cs" or "Kin.cs" or "Carrion.cs" or "Npc.cs" or "Minds.cs"));

    /// One decide for every agent, pursuits written once by goal: Deciding is the one stepper, Minds makes it
    /// for whoever decides, and nothing chooses a body's set of pursuits. A source or rule a body lacks is gated where it
    /// is weighed, by the property it needs.
    [Fact]
    public void OneDecide_ForEveryBody()
    {
        var asm = typeof(Mind).Assembly;
        Assert.Null(asm.GetType("Survival.IPursuits"));
        var steppers = asm.GetTypes().Where(t => typeof(IStepper).IsAssignableFrom(t) && !t.IsInterface).Select(t => t.Name);
        Assert.Equal(["Deciding"], steppers);
        Assert.Matches(@"new\s+Deciding\(world,\s*agent,\s*events\)", Code(ArchitectureTests.SimFile("Minds.cs")));
        Assert.DoesNotMatch(@"HasHands\(", Code(ArchitectureTests.SimFile("Minds.cs")));
        // Each goal is pursued by one method, its name the goal's.
        var pursue = Code(ArchitectureTests.SimFile("Steps.cs"));
        foreach (var goal in new[] { "Warmth", "Water", "Rest", "Food", "Wash", "Health" }) Assert.Matches($@"\bFor{goal}\(priority\)", pursue);
    }

    /// No rule asks what kind of mind an agent has: a rule reads the property that makes the difference. Mind.FromInput
    /// is read only where a choice is handed to input or to the Sim, and by the code that speaks to the player.
    [Fact]
    public void NoRule_AsksAMindsKind()
    {
        var found = new List<string>();
        foreach (var file in ArchitectureTests.SimFiles())
        {
            var code = Code(file);
            foreach (Match m in MindKind.Matches(code)) found.Add($"{Name(file)}: '{m.Value}' asks a mind's kind");
            if (!InputReaders.Contains(Name(file)) && !file.Contains($"{Path.DirectorySeparatorChar}Text{Path.DirectorySeparatorChar}"))
                foreach (Match m in Regex.Matches(code, @"\bFromInput\b")) found.Add($"{Name(file)}: '{m.Value}' outside the code that hands a choice to input");
        }
        Assert.True(found.Count == 0, string.Join("\n", found));
    }

    static readonly Regex MindKind = new(@"\bMind\s+(is|as)\s+(not\s+)?[A-Z]\w*Mind\b|\bMind:\s*[A-Z]\w*Mind\b|\(\w*Mind\)\s*\w+\.Mind\b|\bMind\.GetType\(\)");

    /// Where a choice is handed to input or to the Sim: the minute loop, the one decide, a bystander's mind choosing
    /// whether to help, a proposal's answer, and where the mind is made.
    static readonly HashSet<string> InputReaders = ["Sim.cs", "Scheduler.cs", "Minds.cs", "Combat.cs", "Proposals.cs", "Mind.cs", "World.cs", "Agent.cs"];

    /// The rule above can see a kind check: a cast and a pattern of the shapes it forbids are found.
    [Fact]
    public void TheKindRule_SeesAKindCheck()
    {
        Assert.Matches(MindKind, "if (agent.Mind is AnimalMind) return;");
        Assert.Matches(MindKind, "world.Agent(who) is { Mind: NpcMind } npc");
        Assert.Matches(MindKind, "((PersonMind)agent.Mind).Camp = tile;");
        Assert.DoesNotMatch(MindKind, "agent.Mind is { TravellingWith: not null } mind");
    }

    /// Population is its own module, outside the mouth's forecasts: Fauna's partials are exactly these files, none of them
    /// declares Population, and Fauna holds none of its members.
    [Fact]
    public void Population_IsNotAmongTheMindsFiles()
    {
        string[] faunaFiles = ["Carrion.cs", "Fauna.cs", "Forecasts.cs", "Kin.cs"];
        var found = ArchitectureTests.SimFiles().Where(f => Regex.IsMatch(Code(f), @"\bpartial\s+class\s+Fauna\b")).Select(Name).Order();
        Assert.Equal(faunaFiles.Order(), found);
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var population = typeof(Population).GetMembers(all).Select(m => m.Name).Where(n => !n.StartsWith('<')).ToHashSet();
        Assert.NotEmpty(population);
        Assert.DoesNotContain(typeof(Fauna).GetMembers(all).Select(m => m.Name), population.Contains);
    }

    // ---- one plan model ----

    /// One plan model, and only the runner moves a plan on: Mind alone holds a plan, its steps, its route and its failed
    /// sources, and nothing but PlanRunner writes them. A mind's pursuit returns steps and adopts a plan through the
    /// runner.
    [Fact]
    public void OnlyThePlanRunner_WritesAPlan()
    {
        var holders = typeof(Mind).Assembly.GetTypes().Where(t => !typeof(WorldEvent).IsAssignableFrom(t)) // an event tells of a plan, holding none
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(p => p.PropertyType == typeof(Plan) || p.PropertyType == typeof(List<PlanStep>) || p.PropertyType == typeof(List<FailedSource>)
                    || p.Name == "Route" && p.PropertyType == typeof(List<TileId>))
                .Select(p => $"{t.Name}.{p.Name}"))
            .Order();
        Assert.Equal(["Mind.FailedSources", "Mind.Plan", "Mind.Route", "Mind.Steps", "Pick.Route"], holders); // Pick: the planner's answer, held by no one

        var found = new List<string>();
        foreach (var file in ArchitectureTests.SimFiles().Where(f => Name(f) is not ("PlanRunner.cs" or "Mind.cs")))
            foreach (Match m in PlanWrite.Matches(Code(file))) found.Add($"{Name(file)}: '{m.Value}' writes a plan past the runner");
        Assert.True(found.Count == 0, string.Join("\n", found));
    }

    static readonly Regex PlanWrite = new(@"\.(Plan|Route)\s*=(?!=|>)|\.(Steps|FailedSources|Route)\s*\[[^\]]*\]\s*=(?!=)|\.(Steps|FailedSources|Route)\.(Add|AddRange|Insert|InsertRange|Remove|RemoveAt|RemoveAll|Clear)\("
        + @"|(\bnew\s+Mind\b|\bMind\s+with\b)\s*\{[^}]*\b(Plan|Steps|Route|FailedSources)\s*=(?!=|>)");

    [Fact]
    public void ThePlanRule_SeesAWrite()
    {
        Assert.Matches(PlanWrite, "mind.Plan = new Plan(stat, priority, 0, 60);");
        Assert.Matches(PlanWrite, "mind.Steps[0] = step with { Begun = true };");
        Assert.Matches(PlanWrite, "mind.Steps.RemoveAll(s => s.Verb == StepVerb.Flee);");
        Assert.Matches(PlanWrite, "var mind = new Mind { Memory = memory, Plan = plan };");
        Assert.Matches(PlanWrite, "agent.Mind with { Steps = [] }");
        Assert.DoesNotMatch(PlanWrite, "go with { At = site, Steps = [new PlanStep(verb, site)] }");
        Assert.DoesNotMatch(PlanWrite, "if (mind.Plan == null) return;");
    }

    /// No new plan without news: the runner takes a plan only once the one in force has ended for a reason, and refuses one
    /// taken over it.
    [Fact]
    public void ANewPlanOverOneInForce_IsRefused()
    {
        var w = AnimalStrip(water: T(20));
        var caribou = Caribou(w, T(12), hydrationPct: 0.4);
        Sim.Advance(w, 1);
        Assert.NotNull(caribou.Mind.Plan);
        var runner = new PlanRunner(w, caribou, new WorldView(w, caribou.Mind.Memory), new StubStepper());
        Assert.Throws<InvalidOperationException>(() => runner.Adopt(new Plan(Goal.Rest, Priority.Need, w.Minute, 60), [new PlanStep(StepVerb.Work, caribou.Tile)]));
        runner.ClearPlan(PlanRunner.Done);
        Assert.Equal(PlanRunner.Done, runner.Ended);
        runner.Adopt(new Plan(Goal.Rest, Priority.Need, w.Minute, 60), [new PlanStep(StepVerb.Work, caribou.Tile)]);
    }

    /// Every plan has at least one step: the runner refuses to adopt a plan with none, or to give the plan in force none. The busy
    /// valley's people and animals adopt plans all day without one refused: InABusyValley_NoPlanIsReplacedWithoutNews.
    [Fact]
    public void APlanWithNoSteps_IsNeverAdopted()
    {
        var w = AnimalStrip(water: T(20));
        var caribou = Caribou(w, T(12), hydrationPct: 0.4);
        var runner = new PlanRunner(w, caribou, new WorldView(w, caribou.Mind.Memory), new StubStepper());
        Assert.Throws<InvalidOperationException>(() => runner.Adopt(new Plan(Goal.Water, Priority.Need, w.Minute, 60), []));
        Assert.Null(caribou.Mind.Plan);
        runner.Adopt(new Plan(Goal.Water, Priority.Need, w.Minute, 60), [new PlanStep(StepVerb.Go, T(19))]);
        Assert.Throws<InvalidOperationException>(() => runner.Commit([]));
    }

    /// A busy valley lives a few hours, its plans changing, and Adopt never throws: every person and animal in it takes each
    /// new plan only after its last one ended, and only with a step.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void InABusyValley_NoPlanIsReplacedWithoutNews()
    {
        var w = TestWorlds.New(17);
        Npc.Companion(w);
        var plans = new Dictionary<AgentId, Plan?>();
        int replaced = 0;
        var adoptedBy = new HashSet<bool>();
        for (int minute = 0; minute < 6 * 60; minute++)
        {
            Sim.Advance(w, 1);
            foreach (var a in w.Agents.Values.Where(a => !a.Mind.FromInput))
            {
                if (a.Mind.Plan is not { } now) continue;
                if (plans.TryGetValue(a.Id, out var was) && was!.StartedMinute != now.StartedMinute) replaced++;
                if (!plans.TryGetValue(a.Id, out was) || was!.StartedMinute != now.StartedMinute) adoptedBy.Add(TestKit.IsAnimal(a));
                plans[a.Id] = now;
            }
        }
        Assert.True(replaced > 0, "no plan was replaced: the valley was not busy");
        Assert.Equal([false, true], adoptedBy.Order());
    }

    // ---- walking is not deciding ----

    /// No planner call while walking: from the minute a person and an animal set out until they arrive, each decision is
    /// the walk's, never a weighing of goals, and the plan and its steps are the ones it set out with.
    [Fact]
    public void AWalkOfSeveralTiles_WeighsNoGoals_ForAPersonAndAnAnimal()
    {
        var w = AnimalStrip(water: T(20));
        var caribou = Caribou(w, T(12), hydrationPct: 0.4);
        AssertWalkWeighsNoGoals(w, caribou, T(19));

        var p = PersonStrip();
        var (camp, berries) = (T(5), T(13));
        var npc = Person(p, camp);
        npc.Body.CaloriesKcal = 0;
        TestKit.Give(Items.PileAt(p, berries), Resource.Berries, 2);
        Memory.Of(npc).Places[berries] = new TileMemory { SeenMinute = p.Minute, VisitedMinute = p.Minute, Pile = new() { [Resource.Berries] = 2 } };
        AssertWalkWeighsNoGoals(p, npc, berries);
    }

    static void AssertWalkWeighsNoGoals(World w, Agent agent, TileId to)
    {
        var from = agent.Tile;
        for (int i = 0; i < 60 && agent.Mind.Steps.Count == 0; i++) Sim.Advance(w, 1);
        var plan = Assert.IsType<Plan>(agent.Mind.Plan);
        var stages = new List<(TileId At, Minds.Stage? By)>();
        var chose = agent.Mind.Choice;
        for (int i = 0; i < 6 * 60 && agent.Tile != to; i++)
        {
            var (at, weighed) = (agent.Tile, agent.Mind.LastDecision);
            Sim.Advance(w, 1);
            // A decision made this minute, a new Choice, on a tile between: the walk's own, which ranks nothing.
            if (!ReferenceEquals(chose, agent.Mind.Choice) && at != from && at != to)
            {
                stages.Add((at, agent.Mind.DecidedBy));
                Assert.Same(weighed, agent.Mind.LastDecision);
            }
            chose = agent.Mind.Choice;
            Assert.Same(plan, agent.Mind.Plan);
        }
        Assert.Equal(to, agent.Tile);
        Assert.NotEmpty(stages);
        Assert.All(stages, s => Assert.Equal(Minds.Stage.InForce, s.By));
    }

    /// The plan in force is walked and worked by one stage of Minds.Decide: at its step's tile the verb is done by that stage too,
    /// for a person and an animal, and the ladder chooses only once the plan in force has ended.
    [Fact]
    public void AStepWorkedAtItsTile_IsThePlanInForces_NotTheLadders()
    {
        var w = AnimalStrip(water: T(20));
        var caribou = Caribou(w, T(12), hydrationPct: 0.4);
        AssertWorkedInForce(w, caribou);

        var p = PersonStrip();
        var (camp, berries) = (T(5), T(13));
        var npc = Person(p, camp);
        npc.Body.CaloriesKcal = 0;
        TestKit.Give(Items.PileAt(p, berries), Resource.Berries, 2);
        Memory.Of(npc).Places[berries] = new TileMemory { SeenMinute = p.Minute, VisitedMinute = p.Minute, Pile = new() { [Resource.Berries] = 2 } };
        AssertWorkedInForce(p, npc);
    }

    static void AssertWorkedInForce(World w, Agent agent)
    {
        int workedThere = 0;
        var chose = agent.Mind.Choice;
        for (int i = 0; i < 8 * 60 && workedThere == 0; i++)
        {
            var (before, at, head) = (agent.Mind.Plan, agent.Tile, agent.Mind.Steps.FirstOrDefault());
            Sim.Advance(w, 1);
            if (ReferenceEquals(chose, agent.Mind.Choice)) continue;
            chose = agent.Mind.Choice;
            bool held = before != null && agent.Mind.Plan is { } after && after.StartedMinute == before.StartedMinute;
            if (agent.Mind.DecidedBy == Minds.Stage.Ladder) Assert.False(held, $"the ladder chose at {at} under the plan in force {before}");
            if (held && head?.At == at && agent.Mind.DecidedBy == Minds.Stage.InForce) workedThere++;
        }
        Assert.True(workedThere > 0, $"{agent.Species}: no step worked at its tile by the plan in force");
    }

    // ---- saved ----

    /// Plans survive a save and reload mid-step: in a valley where a person and an animal are each part way along a step,
    /// the world saved and loaded lives on the same as the world that was never saved.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void APlanMidStep_SurvivesASaveAndReload()
    {
        var w = TestWorlds.New(17);
        Npc.Companion(w);
        static bool MidStep(Agent a) => a.Mind.Plan != null && a.Mind.Steps is [var head, ..] && head.At != a.Tile;
        for (int i = 0; i < 12 * 60 && !(w.Agents.Values.Any(a => TestKit.IsNpc(a) && MidStep(a)) && w.Agents.Values.Any(a => TestKit.IsAnimal(a) && MidStep(a))); i++)
            Sim.Advance(w, 1);
        Assert.Contains(w.Agents.Values, a => TestKit.IsNpc(a) && MidStep(a));
        Assert.Contains(w.Agents.Values, a => TestKit.IsAnimal(a) && MidStep(a));

        var loaded = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
        Sim.Advance(w, 90);
        Sim.Advance(loaded, 90);
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
    }

    // ---- worlds ----

    static TileId T(int x, int y = 2) => new(x, y);

    static World AnimalStrip(params TileId[] water)
    {
        var w = PlannerTests.Strip(water: water);
        w.Minute = 9 * 60;
        return w;
    }

    static World PersonStrip()
    {
        var w = AnimalStrip();
        for (int x = 0; x < PlannerTests.Width; x++)
            for (int y = 1; y <= 3; y++) TestKit.NoSmallGame(w, new TileId(x, y));
        return w;
    }

    static Agent Caribou(World w, TileId at, double hydrationPct)
    {
        var a = PlannerTests.Animal(w, Species.Caribou, at, hydrationPct);
        a.Body.CaloriesKcal = Body.CaloriesCapacityKcal(a.Body);
        return a;
    }

    /// With tonight's fire's wood and tinder at camp, so no fire is wanted yet.
    static Agent Person(World w, TileId camp)
    {
        var npc = w.Agent(Npc.Spawn(w, camp, camp));
        TestKit.ClearResources(npc.Mind.Pack);
        TestKit.Give(npc.Mind.Pack, Resource.Tinder, 0.3);
        TestKit.Give(Items.PileAt(w, camp), Resource.OakBranch, 40);
        TestKit.Give(Items.PileAt(w, camp), Resource.Stick, 10);
        Memory.Of(npc).Places[camp] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.OakBranch] = 40, [Resource.Stick] = 10 } };
        return npc;
    }

    sealed class StubStepper : IStepper
    {
        public IReadOnlyList<Interruption> Interrupts => [];
        public Move? Cross(Direction dir) => null;
        public StepWork Work(PlanStep step) => StepWork.Done;
        public bool HandsBack(PlanStep step) => false;
        public bool IsSource(PlanStep step) => false;
    }
}
