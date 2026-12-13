using System.Globalization;

namespace Survival;

/// How a line should feel: good news, bad news, a rare find, or neither. The UI picks its colour.
public enum Tone { Plain, Good, Bad, Rare }

/// One line of what happened, in the player's words. Event is what it tells of (the UI picks an icon by it).
public sealed record Narrated(long Minute, string Text, Tone Tone, WorldEvent Event);

/// The player's words for what happens in the world, the one place they are written: the CLI and the
/// web host both read them. Second person, present tense, short (principles: narrative). Names come
/// from Names. Nothing here decides anything.
public static class Narration
{
    /// The lines a step's events tell the player, in order: what they did and felt, and what anyone did on
    /// the tile where they stood watching (Witnessed), repeats merged. The time away is the receipt's (Noticed).
    public static List<Narrated> Heard(World world, IEnumerable<WorldEvent> events)
    {
        var told = new List<WorldEvent>();
        foreach (var e in events)
        {
            if (e is Witnessed w) told.AddRange(w.Seen);
            else if (ForPlayer(world, e) != null) told.Add(e);
        }
        return [.. Merged(told).Select(e => Of(world, e)).OfType<Narrated>()];
    }

    public const int MergeMinutes = 10;

    /// Each run of one act (equal but for minute and amount, within MergeMinutes of the first) folded into its first, summed.
    public static List<WorldEvent> Merged(IEnumerable<WorldEvent> events)
    {
        var merged = new List<WorldEvent>();
        foreach (var e in events)
        {
            if (merged.Count > 0 && Fold(merged[^1], e) is { } folded) merged[^1] = folded;
            else merged.Add(e);
        }
        return merged;
    }

    static WorldEvent? Fold(WorldEvent first, WorldEvent next) => next.Minute - first.Minute > MergeMinutes ? null : (first, next) switch
    {
        (PickedUp a, PickedUp b) when a with { Minute = b.Minute, Kg = b.Kg, Pieces = b.Pieces } == b => a with { Kg = a.Kg + b.Kg, Pieces = a.Pieces + b.Pieces },
        (PutOnPile a, PutOnPile b) when a with { Minute = b.Minute, Kg = b.Kg, Pieces = b.Pieces } == b => a with { Kg = a.Kg + b.Kg, Pieces = a.Pieces + b.Pieces },
        (FuelAdded a, FuelAdded b) when a with { Minute = b.Minute, Kg = b.Kg, Pieces = b.Pieces } == b => a with { Kg = a.Kg + b.Kg, Pieces = a.Pieces + b.Pieces },
        _ => null,
    };

    /// The line for an event the player should hear about, or null for the ones they should not:
    /// another's private business, a step's bookkeeping, a fire out of their reach.
    public static Narrated? ForPlayer(World world, WorldEvent e)
    {
        var me = AgentId.Player;
        var here = world.Agents.TryGetValue(me, out var p) ? p.Tile : (TileId?)null;
        // Heard on the tile, awake or asleep: what memory takes in asleep (Memories.Hear), so waking does not tell it again.
        bool mine = e.Tile == here && Memories.Audible(e) || e switch
        {
            EffectStarted x => x.Who == me,
            EffectEnded x => x.Who == me,
            BleedingStarted x => x.Who == me,
            Frostbitten x => x.Who == me,
            BleedingStopped x => x.Who == me,
            DeprivationStarted x => x.Who == me,
            DeprivationEnded x => x.Who == me,
            Died x => x.Who == me,
            Exhausted x => x.Who == me,
            FullyRested x => x.Who == me,
            SleptBadly x => x.Who == me,
            FoundRemains x => x.Who == me,
            FireLit x => x.By == me,
            FireStartFailed x => x.Who == me,
            FuelAdded x => x.By == me,
            Moved x => x.Who == me,
            Injured x => x.Who == me || Combat.EncounterOf(world, me) is { } fight && fight.Units.Any(u => u.Agent == x.Who), // a blow in your fight is seen
            CrossedThePass x => x.Who == me,
            Gathered x => x.Who == me,
            Dropped x => x.Who == me,
            LeftBehind x => x.Who == me,
            PutOnPile x => x.Who == me,
            PickedUp x => x.Who == me,
            PoolDiscovered x => x.Who == me,
            TutorialShown x => x.Who == me,
            TreeFelled x => x.Who == me,
            Ate x => x.Who == me,
            UsedRemedy x => x.Who == me,
            Drank x => x.Who == me,
            Washed x => x.Who == me,
            PouredOut x => x.Who == me,
            Butchered x => x.Who == me && x.Finished,
            Killed x => x.By == me || Watched(world, x, p),
            SmallGameTaken x => x.Who == me,
            SnareChecked x => x.Who == me,
            EncounterEnded x => x.Agent == me,
            Built x => x.Who == me,
            SkillLeveledUp x => x.Who == me,
            Made x => x.Who == me,
            ProjectAbandoned x => x.Who == me,
            Gave x => x.Who == me || x.To == me,
            Answered x => x.Who == me || x.To == me,
            TalkEnded x => x.Who == me,
            JobClosed x => world.Agents.GetValueOrDefault(x.Who)?.Mind.Job?.AskedBy == me,
            Asked x => x.Of == me,
            _ => false,
        };
        return mine ? Of(world, e) : null;
    }

    /// The line for an event, whoever it concerns (a receipt tells what others did at camp too), or
    /// null for an event that is never told (a step's refused plan, a receipt itself).
    public static Narrated? Of(World world, WorldEvent e)
    {
        bool Me(AgentId id) => id == AgentId.Player;
        string Who(AgentId id) => Me(id) ? "You" : Names.Cap(Cause.Describe(world, id));
        // "You light", "A person lights": the verb agrees with who did it.
        string Does(AgentId id, string verb) => $"{Who(id)} {(Me(id) ? verb : Third(verb))}";
        string Is(AgentId id) => Me(id) ? "You are" : $"{Who(id)} is";
        string Whom(AgentId id) => Me(id) ? "you" : Who(id);
        (string Text, Tone Tone)? line = e switch
        {
            // Grime builds from the first minute and comes back the minute after a wash: the wash is told instead.
            EffectStarted { Kind: EffectKind.Dirty } or EffectEnded { Kind: EffectKind.Dirty } => null,
            // Soreness starts with any walk and stiffness with any night, and both fade by themselves: the conditions show them.
            EffectStarted { Kind: EffectKind.Sore or EffectKind.Stiff } or EffectEnded { Kind: EffectKind.Sore or EffectKind.Stiff } => null,
            EffectStarted x => ($"{Is(x.Who)} {Names.Of(x.Kind)}.", x.Kind == EffectKind.Sweating ? Tone.Plain : Effects.IsBenign(x.Kind) ? Tone.Good : Tone.Bad),
            EffectEnded x => ($"{Is(x.Who)} no longer {Names.Of(x.Kind)}.", Effects.IsBenign(x.Kind) ? Tone.Plain : Tone.Good),
            BleedingStarted x => ($"{Is(x.Who)} bleeding.", Tone.Bad),
            Frostbitten x => ($"The {Names.Digits(x.Site)} of {(Me(x.Who) ? "your" : Who(x.Who) + "'s")} {Names.Where(x.Region, x.Site)} are frostbitten.", Tone.Bad),
            BleedingStopped x => ($"{Is(x.Who)} no longer bleeding.", Tone.Good),
            DeprivationStarted x => ($"{Is(x.Who)} {Names.Of(x.Kind)}.", Tone.Bad),
            DeprivationEnded x => ($"{Is(x.Who)} no longer {Names.Of(x.Kind)}.", Tone.Good),
            Died x => (Me(x.Who) ? "You die." : $"{Who(x.Who)} dies.", Tone.Bad),
            Exhausted x => ($"{Is(x.Who)} exhausted.", Tone.Bad),
            FullyRested x => ($"{Is(x.Who)} fully rested.", Tone.Good),
            SleptBadly x => ($"{Does(x.Who, "sleep")} badly, alone.", Tone.Bad),
            FoundRemains x => ($"{Does(x.Who, "find")} {Names.Person(world, x.Dead)}'s {Names.Of(x.Remains)}.", Tone.Bad),
            FireLit x => ($"{Does(x.By, "light")} a fire.", Tone.Good),
            FireStartFailed x => ($"The fire fails to catch ({Pct(x.ChancePct)} chance).", Tone.Bad),
            FuelAdded x => ($"{Does(x.By, "add")} {Names.Amount(x.Fuel, x.Kg, x.Pieces)} to the fire.", Tone.Plain),
            FireBurnedToEmbers => ("The fire burns down to embers.", Tone.Bad),
            FireDied => ("The fire goes out.", Tone.Bad),
            TransformationFinished x => ($"{Names.Cap(Names.Amount(x.Made, x.Kg, 1))} {(Stations.FromSnow(x.Recipe) ? "waits" : "is done")} at the {Stations.Word(x.Station)}.", Tone.Good),
            TransformationStopped x => (x.Why switch
            {
                TransformationStop.FireOut => $"The fire goes out with {string.Join(" and ", x.Left.Distinct().Select(r => Names.Of(r)))} on it.",
                TransformationStop.Raining => $"Rain stops the drying of {string.Join(" and ", x.Left.Distinct().Select(r => Names.Of(r)))} on the rack.",
                TransformationStop.Snowing => $"Snow stops the drying of {string.Join(" and ", x.Left.Distinct().Select(r => Names.Of(r)))} on the rack.",
            }, Tone.Bad),
            // The map shows where you are: only a named place, reached for the first time, is told.
            Moved { FirstArrival: true } x when IsNamed(Map.Of(world), x.To) => ($"{Does(x.Who, "reach")} {Place(world, x.To)}.", Tone.Plain),
            Injured x => (Me(x.Who) ? InjuredLine(x)
                : world.Agents.TryGetValue(x.Who, out var hurt) && !Fauna.HasHands(hurt) ? $"A {Names.Of(hurt.Species)} is hurt." // one of the herd, not the herd
                : $"{Who(x.Who)} is hurt.", Tone.Bad),
            CrossedThePass x => ($"{Does(x.Who, "cross")} the pass.", Tone.Rare),
            Gathered x => x.What.Length > 0 ? ($"{Does(x.Who, "gather")} {Haul(x.What)}.", Tone.Good)
                : Me(x.Who) && x.Density is not null ? (Content.Tables.Foraging.Failure, Tone.Bad) : ($"{Does(x.Who, "find")} nothing.", Tone.Bad),
            Dropped x => ($"No room in the pack: {Haul(x.What)} left on the ground.", Tone.Bad),
            LeftBehind x => ($"No room in the pack: {Names.Amount(x.Resource, x.Kg, x.Pieces)} left in the {(x.From is CacheKind k ? Names.Of(k) : "pile")}.", Tone.Bad),
            PutOnPile x => ($"{Does(x.Who, "put")} down {Names.Amount(x.Resource, x.Kg, x.Pieces)}.", Tone.Plain),
            PickedUp x => (x.Taken ? $"{Does(x.Who, "take")} {Names.Amount(x.Resource, x.Kg, x.Pieces)} from the {(x.From is StationKind k ? Stations.Word(k) : "pile")}." : $"{Does(x.Who, "pick")} up {Names.Amount(x.Resource, x.Kg, x.Pieces)}.",
                x.Taken ? Tone.Bad : Tone.Plain),
            PoolDiscovered x => (Me(x.Who) && Pools.FoundLine(world, x.Pool) is string found ? found : $"{Does(x.Who, "find")} {Names.Lower(x.Name)}.", Tone.Rare),
            TutorialShown x => (Tutorials.Text(x.Tutorial, x.Kg), Tone.Plain),
            TreeFelled => ("The tree comes down.", Tone.Good),
            UsedRemedy x when Remedies.DraughtOf(x.Remedy) != null => ($"{Does(x.Who, Remedies.IsDrunk(x.Remedy) ? "drink" : "chew")} {Names.Dose(x.Remedy)}.", Tone.Good),
            UsedRemedy x => ($"{Does(x.Who, "put")} {Names.Dose(x.Remedy)} on {x.Injury}.", Tone.Good),
            Ate x => ($"{Does(x.Who, "eat")} {Names.Amount(x.Food, x.Kg, x.Pieces)}.", Tone.Plain),
            Gave x => ($"{Does(x.Who, "give")} {Whom(x.To)} {Names.Amount(x.Resource, x.Kg, x.Pieces)}.", Tone.Plain),
            TalkEnded x => (x.MinutesShared > 0 ? $"{Who(x.Who)} talked with {Whom(x.With)} for {x.MinutesShared} minute{(x.MinutesShared == 1 ? "" : "s")}; {Who(x.With)} {Ended(x.Why)}."
                : $"{Who(x.With)} {Ended(x.Why)} before {Whom(x.Who)} could talk.", Tone.Plain),
            Answered x => AnswerLine(world, x, Who(x.Who), Whom(x.To)),
            JobClosed x when world.Agents.GetValueOrDefault(x.Who)?.Mind.Job is { } job
                => ($"{Who(x.Who)} is done with the work: {BandWords.Job(world, job)}, {x.Reason}.", Tone.Plain),
            Asked x => (Me(x.Of) ? $"{Who(x.Who)} asks if you can spare some {Asked(x.For)}." : $"{Who(x.Who)} asks {Who(x.Of)} for {Asked(x.For)}.", Tone.Plain),
            GoesFor x => ($"{Who(x.Who)} {GoesLine(x.For)}.", Tone.Plain),
            Washed x => ($"{Does(x.Who, "wash")} {x.In switch { WashedIn.Snow => "with snow", WashedIn.CarriedWater => "with carried water", WashedIn.Water => "in the water", _ => throw new NotSupportedException($"No words for washing in {x.In}") }}, and {(Me(x.Who) ? "are" : "is")} left damp.", Tone.Plain),
            Drank x => ($"{Does(x.Who, "drink")} {Names.Liters(x.Liters)}.", Tone.Plain),
            PouredOut x => ($"{Does(x.Who, "pour")} out {Names.Liters(x.Liters)} of water.", Tone.Plain),
            Butchered x => ($"{Does(x.Who, "finish")} butchering.", Tone.Good),
            Killed x => (x.By is AgentId by ? $"{Does(by, world.Agents.TryGetValue(by, out var killer) && !Fauna.HasHands(killer) ? "bring down" : "kill")} a {Names.Of(x.Species)}." : $"A {Names.Of(x.Species)} dies.", Tone.Rare),
            SmallGameTaken x => ($"{Does(x.Who, "take")} a {Names.Of(x.Species)}.", Tone.Good),
            SnareChecked { BrokenBy: { } by } x => ($"The snare is broken. {Names.Cap(Names.A(Names.Of(by)))} has "
                + (x.Caught is { } left ? $"been at the {Names.Of(left)} in it." : "broken it."), Tone.Bad),
            SnareChecked x => ((x.Caught is { } animal ? $"{Does(x.Who, "take")} a {Names.Of(animal)} from the snare." : "The snare is empty.")
                + (x.UsedUp ? " It is worn out." : ""), x.Caught != null ? Tone.Good : Tone.Plain),
            EncounterEnded x => ($"The fight is over: {EncounterResult(x.Result)}.", x.Result is CombatResult.Victory or CombatResult.AnimalFled ? Tone.Good : Tone.Bad),
            WoundedEscaped x => ($"A wounded {Names.Of(x.Species)} gets away.", Tone.Bad),
            Built x when Recipes.Get(x.Recipe).Result.Camp => ($"{Does(x.Who, "make")} camp.", Tone.Good),
            Built x => ($"{Does(x.Who, Recipes.Get(x.Recipe).Requires.Contains(Requirement.Tent) ? "pitch" : "build")} the {Names.Lower(Recipes.Get(x.Recipe).Name)}.", Tone.Good),
            ShelterCollapsed x => ($"The {Names.Lower(x.Name)} comes down.", Tone.Bad),
            SkillLeveledUp x => ($"{Names.Title(x.Skill)} rises to {x.Level}.", Tone.Rare),
            Made x => MadeLine(world, x),
            ProjectAbandoned x => (x.Target is { } kind ? $"{Does(x.Who, "give")} up {Making.Doing(Recipes.Get(x.Recipe))} the {Names.GearWords(kind)}."
                : $"{Does(x.Who, "give")} up on the {Names.Lower(Recipes.Get(x.Recipe).Name)}.", Tone.Plain),
            _ => null,
        };
        return line is { } l ? new Narrated(e.Minute, l.Text, l.Tone, e) : null;
    }

    /// How a talk the other person cut short ended, after their name.
    public static string Ended(TalkEnd why) => why switch
    {
        TalkEnd.Left => "left",
        TalkEnd.FellAsleep => "fell asleep",
        TalkEnd.Died => "died",
    };

    /// Why a transformation is slow or stopped, as the station's menu says it.
    public static string Why(Slowed why) => why switch
    {
        Slowed.FireLow => "the fire is low",
        Slowed.Embers => "the fire is down to embers",
        Slowed.FireOut => "the fire is out",
        Slowed.Snowing => "snow is falling on it",
        Slowed.Raining => "rain is falling on it",
        Slowed.NoSnow => "there is no snow left here to melt",
    };

    /// What speeds drying, as the rack's menu says it.
    public static string Why(Sped why) => why switch
    {
        Sped.FireBeside => "the fire beside it speeds it",
        Sped.WarmAir => "the warm air speeds it",
        Sped.Wind => "the wind speeds it",
    };

    public static string Change(Change c) => c.Kind switch
    {
        ChangeKind.Fire => c.Now == null ? "The fire pit is gone."
            : c.Was == null ? $"A fire here: {Phase(c.Now)}."
            : $"The fire was {Phase(c.Was)}. Now it is {Phase(c.Now)}.",
        ChangeKind.Pile => PileChange(Stuff(c.Subject), c.Was, c.Now),
        ChangeKind.Carcass => c.Now == null ? $"The {c.Subject.ToLowerInvariant()} carcass is gone." : $"A {c.Subject.ToLowerInvariant()} carcass lies here.",
        ChangeKind.Shelter => c.Now == null ? $"The {(c.Was ?? "shelter").ToLowerInvariant()} is gone." : $"A {c.Now.ToLowerInvariant()} stands here.",
        _ => throw new ArgumentOutOfRangeException(nameof(c), c.Kind, null),
    };

    /// What prints say, without the maker: "heading north, fresh".
    public static string Reading(TrackSign s) =>
        (s.Pattern switch
        {
            TrafficPattern.Heading => $"heading {Names.Of(s.Heading)}",
            TrafficPattern.NorthSouth => "north-south traffic",
            TrafficPattern.EastWest => "east-west traffic",
            TrafficPattern.Mixed => "mixed traffic",
            _ => throw new ArgumentOutOfRangeException(nameof(s), s.Pattern, null),
        }) + (s.FreshnessPct > 0.8 ? ", fresh" : s.FreshnessPct < 0.3 ? ", old" : "");

    /// A place as a sentence names it: "Forest Camp", "the plain", "the forest by the river".
    public static string Place(World world, TileId t)
    {
        var m = Map.Of(world);
        if (IsNamed(m, t)) return Map.Describe(m, t, world.Minute);
        return $"the {Names.TerrainOf(m, t, world.Minute)}{(m.BesideRiver(t) ? " by the river" : "")}";
    }

    static bool IsNamed(GeneratedMap m, TileId t) => m.SiteAt(t) != null || t == m.Camp || m.CaveAt(t) != Cave.None;

    static (string, Tone) MadeLine(World world, Made m)
    {
        var r = Recipes.Get(m.Recipe);
        string name = Names.Lower(r.Name);
        string you = m.Who == AgentId.Player ? "You" : Names.Cap(Cause.Describe(world, m.Who));
        if (m.Target is { } kind)
            return m.Succeeded ? ($"{you} {Making.Verb(r)}{(m.Who == AgentId.Player ? "" : "s")} the {Names.GearWords(kind)}.", Tone.Good)
                : ($"{Names.Cap(Making.Doing(r))} the {Names.GearWords(kind)} goes wrong.", Tone.Bad);
        if (!m.Succeeded) return ($"The {name} fails.", Tone.Bad);
        string make = m.Who == AgentId.Player ? "make" : "makes";
        return (m.ExtraGear.Count > 0 ? $"{you} {make} a {name}, and offcuts for more." : $"{you} {make} a {name}.", Tone.Good);
    }

    static string EncounterResult(CombatResult r) => r switch
    {
        CombatResult.Victory => "you won",
        CombatResult.Defeat => "you lost",
        CombatResult.Fled => "you got away",
        CombatResult.AnimalFled => "it ran",
        CombatResult.AnimalDisengaged => "it backed off",
        _ => throw new ArgumentOutOfRangeException(nameof(r), r, null),
    };

    /// An animal's kill on the player's own tile, seen: they are awake.
    static bool Watched(World world, Killed k, Agent? player) =>
        player != null && k.Tile == player.Tile && !Body.IsAsleep(player.Body)
        && k.By is AgentId by && world.Agents.TryGetValue(by, out var killer) && !Fauna.HasHands(killer);

    static string Third(string verb) => verb switch
    {
        "reach" or "finish" or "cross" or "wash" or "pitch" => verb + "es",
        "bring down" => "brings down",
        _ => verb + "s",
    };

    static string Phase(string phase) => Names.Of(Enum.Parse<FirePhase>(phase));

    static Resource Stuff(string resource) => Enum.TryParse<Resource>(resource, out var r) ? r
        : throw new ArgumentException($"A pile change names no resource: '{resource}'", nameof(resource));

    /// The kilos Memory kept as text: water in liters (Names.Liters), the rest as kept.
    static string PileChange(Resource r, string? was, string? now)
    {
        string Held(string kg) => Names.InLiters(r) ? Names.Liters(double.Parse(kg, CultureInfo.InvariantCulture)) : $"{kg} kg";
        return now == null ? $"The {Names.Of(r)} in the pile is gone."
            : was == null ? $"{Held(now)} {Names.Of(r)} in the pile."
            : $"The pile's {Names.Of(r)}: {Held(was)}, now {Held(now)}.";
    }

    static string Pct(double p) => (p * 100).ToString("0", CultureInfo.InvariantCulture) + "%";

    /// Items.Describe's "3 sticks, 50 g birch bark, Hand Drill" as "3 sticks, 50 g birch bark, hand drill".
    static string Haul(string what) =>
        string.Join(", ", what.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(part =>
            Items.GearKinds.Values.Any(g => g.Name == part) ? part.ToLowerInvariant() : part));

    /// The answer to a proposal; a no names its cause and, where there is one, what would change it.
    static (string, Tone) AnswerLine(World world, Answered x, string who, string to) => (x.Proposal, x.Answer) switch
    {
        (Proposal.GoYourOwnWay, _) => ($"{Names.Cap(to)} and {who} go separate ways.", Tone.Plain),
        (Proposal.WouldYou, Answer.Agreed) => ($"{who} agrees to {BandWords.Job(world, x.Job!)}.", Tone.Good),
        (Proposal.ComeWithMe, Answer.Agreed) => ($"{who} agrees to come with {to}.", Tone.Good),
        (_, Answer.Agreed) => throw new NotSupportedException($"An agreed {x.Proposal} is told by its gift"),
        _ => ($"{who} refuses {WhatWasAsked(world, x, to)}: {Because(x, to)}.", Tone.Bad),
    };

    static string WhatWasAsked(World world, Answered x, string to) => x.Proposal switch
    {
        Proposal.WouldYou => $"to {BandWords.Job(world, x.Job!)}",
        Proposal.ComeWithMe => $"to come with {to}",
        Proposal.AskForWater or Proposal.AskForFood => $"{to} {Asked(x.Proposal)}",
        Proposal.GoYourOwnWay => throw new NotSupportedException("Parting is never refused"),
    };

    static string Because(Answered x, string to) => x.Answer switch
    {
        Answer.ThinksTooLittle => $"their opinion of {to} is {Signed(x.Opinion!.Value)}, and {Takes(x.Proposal)} takes {Signed(Proposals.AgreesAtOpinion(x.Proposal))}; "
            + "time together, gifts and help at their camp raise it",
        Answer.SeeingToItself => $"they are {CriticalWord(x.Need!.Value)}, and see to that first",
        Answer.NoneToSpare => "they have none to spare",
        Answer.Agreed => throw new NotSupportedException("An agreed proposal has no cause to give"),
    };

    static string Takes(Proposal p) => p switch
    {
        Proposal.WouldYou => "work",
        Proposal.ComeWithMe => "coming along",
        Proposal.AskForWater or Proposal.AskForFood => "sharing",
        Proposal.GoYourOwnWay => throw new NotSupportedException("Parting needs no one's consent"),
    };

    /// As the page writes an opinion, a sign and two places; rounded down, so one that fell short never reads as the line itself.
    static string Signed(double opinion)
    {
        double hundredths = Math.Floor(Math.Round(opinion * 100, 6));
        return (hundredths > 0 ? "+" : hundredths < 0 ? "\u2212" : "") + Math.Abs(hundredths / 100).ToString("0.00", CultureInfo.InvariantCulture);
    }

    static string CriticalWord(Stat need) => need switch
    {
        Stat.Warmth => "freezing",
        Stat.Water => "parched",
        Stat.Food => "starving",
        Stat.Rest => "close to dropping from lack of sleep",
        Stat.Health => "badly hurt",
        Stat.Dirty or Stat.Company => throw new ArgumentOutOfRangeException(nameof(need), need, "Never Critical"),
    };

    static string Asked(Proposal p) => p == Proposal.AskForWater ? "water" : "food";

    static string Asked(Stat s) => s == Stat.Water ? "water" : s == Stat.Food ? "food" : throw new NotSupportedException($"{s} is not asked for");

    static string GoesLine(Stat s) => s switch
    {
        Stat.Water => "goes for water",
        Stat.Food => "goes for food",
        Stat.Warmth => "goes to get warm",
        Stat.Rest => "goes to rest",
        Stat.Health => "goes to see to their wounds",
        Stat.Dirty => "goes to wash",
        Stat.Company => "goes to find company",
    };

    /// The player's injury as it lands: "A bruise on your left hand, from a fall on rock."
    static string InjuredLine(Injured x)
    {
        string from = x.By is { } by ? $", from {by.What}" : "";
        return x.Kind is InjuryKind kind and not InjuryKind.Internal
            ? $"{Names.Cap(Names.A(Names.Of(kind)))} on your {Names.Where(x.Region, x.Site)}{from}."
            : $"You hurt your {x.Region.ToLowerInvariant()}{from}.";
    }
}
