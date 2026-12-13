namespace Survival;

/// Eating and drinking, the same verbs for every body: what every body shares is checked here (its mouth, its gut), and
/// what differs by body (where it takes food from, how much a minute) is its IFeeding's.
public static class Feeding
{
    static readonly IFeeding WithHands = new HandFeeding(), MouthAlone = new MouthFeeding();

    internal static IFeeding Of(Agent agent) => Fauna.HasHands(agent) ? WithHands : MouthAlone;

    public static bool WhereItLies(Agent agent) => Of(agent).WhereItLies;

    internal static ActivityDef EatDef(Func<World, Agent, Eat, Verb, Verb> offer) => Def<Eat>("eat", Refusal, offer);

    internal static ActivityDef DrinkDef() => Def<Drink>("drink", Refusal, null);

    static ActivityDef<T> Def<T>(string name, Func<World, T, Refusal?> refuse, Func<World, Agent, T, Verb, Verb>? offer) where T : Activity => new(name)
    {
        Refuse = refuse,
        Begin = (world, a, events) => Of(world.Agent(a.Who)).Begin(world, world.Agent(a.Who), a, events),
        Minute = (world, agent, d, events) => Of(agent).Minute(world, agent, d, events),
        End = (world, agent, d, events) => Of(agent).End(world, agent, d, events),
        Holds = Hold.Busy,
        Page = _ => name,
        Offer = offer,
    };

    /// A Never of its gut's or feeding's outranks its mouth (Crippled.ToEat), so a crippled body is not offered it.
    public static Refusal? Refusal(World world, Eat eat)
    {
        if (eat.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(eat), eat.Kg, "Eat a positive amount");
        var agent = world.Agent(eat.Who);
        if (Remains.IsPerson(agent) && IsAPerson(world, eat.From)) return Remains.NoOneEatsAPerson;
        return NeverOrMouth(world, agent, Gut(agent, eat) ?? Of(agent).Refusal(world, agent, eat));
    }

    static bool IsAPerson(World world, LocationFeature? from) => from is { Kind: LocationFeatureKind.Body }
        || from is { Kind: LocationFeatureKind.Carcass } c && Carcasses.Find(world, c.Tile, c.Index) is { } carcass && Remains.IsAPersons(carcass);

    public static Refusal? Refusal(World world, Drink drink)
    {
        if (drink.Liters <= 0) throw new ArgumentOutOfRangeException(nameof(drink), drink.Liters, "Drink a positive amount");
        var agent = world.Agent(drink.Who);
        return NeverOrMouth(world, agent, Of(agent).Refusal(world, agent, drink));
    }

    static Refusal? NeverOrMouth(World world, Agent agent, Refusal? body) => body is { Never: true } ? body : Mouth(world, agent) ?? body;

    /// Water some body drinks here (snow a mouth takes as it lies), so every body is offered Drink and its own refuses it.
    public static bool WaterHere(World world, Agent agent) => Of(agent).FindsWater(world, agent) || Stations.SnowToMelt(world, agent.Tile);

    static Refusal? Mouth(World world, Agent agent) => Crippled.Refusal(world, agent, Crippled.ToEat(agent.Species));

    /// Forage it grazes off a pool, meat off a carcass or body, its diet's foods from a store, any food it holds.
    static Refusal? Gut(Agent agent, Eat eat) => eat.From is not { } from
        ? Items.Resources[eat.Food].Category == ResourceCategory.Food ? null : new($"{Names.Cap(Names.Of(eat.Food))} is not food")
        : from.Kind switch
        {
            LocationFeatureKind.Pool => Takes(Fauna.Grazes(agent.Species), eat.Food, "its gut takes no forage: it grazes nothing", "it does not graze"),
            LocationFeatureKind.Carcass or LocationFeatureKind.Body => Fauna.Eats(agent.Species).Contains(Resource.RawMeat) ? null
                : new("its gut takes no meat", Never: true),
            LocationFeatureKind.Pile or LocationFeatureKind.Cache or LocationFeatureKind.Fire or LocationFeatureKind.Rack
                or LocationFeatureKind.Agent or LocationFeatureKind.Shelter or LocationFeatureKind.Track or LocationFeatureKind.Trodden
                or LocationFeatureKind.Bedding or LocationFeatureKind.Snare or LocationFeatureKind.Grave => Takes(Fauna.Eats(agent.Species), eat.Food, "its gut takes none of it", "it does not eat"),
        };

    static Refusal? Takes(IReadOnlyList<Resource> takes, Resource food, string none, string not) =>
        takes.Contains(food) ? null : takes.Count == 0 ? new(none, Never: true) : new($"{not} {Names.Of(food)}");
}
