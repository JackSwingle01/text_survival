namespace Survival;

/// Their order is the order of Activity's kinds in the save's format (Save.Format): a new one goes at the end of its owner's list.
public static class Activities
{
    static readonly ActivityDef[] Idle =
    [
        new ActivityDef<Wait>("wait") { Refuse = (_, _) => null, AsleepMay = _ => true, Holds = Hold.Idle, Chunking = Chunking.InChunks, Page = _ => "wait" },
        new ActivityDef<Rest>("rest") { Refuse = (_, _) => null, AsleepMay = _ => true, Holds = Hold.Idle, Chunking = Chunking.InChunks, Page = _ => "rest" },
        new ActivityDef<Sleep>("sleep")
        {
            Refuse = (_, _) => null, AsleepMay = _ => true, Holds = Hold.Asleep, Chunking = Chunking.InChunks, Page = _ => "sleep",
            Offer = (_, _, _, v) => v with { Durations = Verbs.SleepDurations }, End = (w, a, _, events) => Company.EndSleep(w, a, events),
        },
    ];

    static readonly Lazy<(IReadOnlyList<ActivityDef> All, Dictionary<Type, ActivityDef> ByType)> Registry = new(() =>
    {
        ActivityDef[] all = [.. Idle, .. Fire.Activities, .. Work.Activities, .. Combat.Activities, .. Traversal.Activities,
            .. Fauna.Activities, .. Shelters.Activities, .. Making.Activities, .. Stations.Activities, .. SmallGame.Activities, .. Snares.Activities, .. SmallGameDens.Activities,
            .. Proposals.Activities, .. Talking.Activities];
        var byType = new Dictionary<Type, ActivityDef>();
        foreach (var d in all) byType.TryAdd(d.Type, d);
        return (all, byType);
    });

    public static IReadOnlyList<ActivityDef> All => Registry.Value.All;

    public static ActivityDef Of(Activity a) => Of(a.GetType());

    public static string Save<T>() where T : Activity => Of(typeof(T)).Save;

    static ActivityDef Of(Type t) =>
        Registry.Value.ByType.TryGetValue(t, out var d) ? d : throw new NotSupportedException($"No declaration for activity {t.Name}");

    public static Hold HoldOf<T>() where T : Activity =>
        Of(typeof(T)).Holds ?? throw new NotSupportedException($"{typeof(T).Name}'s hold depends on where it is done");
}
