namespace Survival;

/// GLOSSARY: Technology. Who knows what, and the study that teaches it: at a curing rack by a burning fire, a minute at a time,
/// kept between sittings.
public static class Technologies
{
    public const string NoRack = "no rack here to study at", NoFire = "no fire burning to study by";

    public static IEnumerable<Technology> All => Content.Tables.Technologies.Values;

    public static string NameOf(string id) => Names.Lower(Get(id).Name);

    public static Technology Get(string id) =>
        Content.Tables.Technologies.TryGetValue(id, out var t) ? t : throw new ArgumentException($"no technology '{id}'", nameof(id));

    public static bool Knows(Mind mind, string id) => mind.Knows?.Contains(id) == true;

    public static void Teach(Mind mind, string id)
    {
        Get(id);
        (mind.Knows ??= []).Add(id);
        mind.Studied?.Remove(id);
        if (mind.Studied?.Count == 0) mind.Studied = null;
    }

    /// A recipe naming a technology this mind does not know.
    public static Refusal? Refusal(Mind mind, Recipe r) =>
        r.Technology is { } id && !Knows(mind, id) ? new($"you don't know {NameOf(id)}", new MissingTechnology(id)) : null;

    public static int StudiedMinutes(Mind mind, string id) => mind.Studied?.GetValueOrDefault(id) ?? 0;

    /// Studying: one technology not yet known, where a rack stands and a fire burns.
    public static Refusal? Refusal(World world, Study s)
    {
        var agent = world.Agent(s.Who);
        Get(s.Technology);
        if (Crippled.Refusal(world, agent, Faculty.Dexterity) is { } crippled) return crippled;
        if (Knows(agent.Mind, s.Technology)) return new($"you already know {NameOf(s.Technology)}");
        if (!world.Racks.Values.Any(r => r.Tile == agent.Tile)) return new(NoRack);
        if (Fire.CurrentPitAt(world, agent.Tile) is not { } pit || !Fire.IsActive(pit)) return new(NoFire, new MissingState(Lack.BurningFire));
        return null;
    }

    static StopReason? Minute(World world, Agent agent, Doing d)
    {
        var s = (Study)d.Activity;
        if (Refusal(world, s) is { } refused) return StopReason.Interrupted(refused.Reason);
        int studied = StudiedMinutes(agent.Mind, s.Technology) + 1;
        if (studied < Get(s.Technology).StudyMinutes)
        {
            (agent.Mind.Studied ??= [])[s.Technology] = studied;
            return null;
        }
        Teach(agent.Mind, s.Technology);
        return StopReason.Finished($"learned {NameOf(s.Technology)}");
    }

    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<Study>("study")
        {
            Refuse = Refusal,
            Minute = (world, agent, d, _) => Minute(world, agent, d),
            Holds = Hold.Busy,
            Chunking = Chunking.HeldInChunks,
            Page = _ => "study",
        },
    ];

    /// Study, at a rack, for each technology its person does not know.
    internal static IEnumerable<(string Label, Activity Activity, int Minutes)> Verbs(Agent agent) =>
        All.Where(t => !Knows(agent.Mind, t.Id)).Select(t => ($"Study {Names.Lower(t.Name)}", (Activity)new Study(agent.Id, t.Id),
            t.StudyMinutes - StudiedMinutes(agent.Mind, t.Id)));
}
