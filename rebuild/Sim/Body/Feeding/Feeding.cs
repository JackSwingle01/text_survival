namespace Survival;

/// Eating and drinking, the same verbs for every body: what every body shares is checked here (its mouth, its gut), and
/// what differs by body (where it takes food from, how much a minute) is its IFeeding's.
public static class Feeding
{
    static readonly IFeeding WithHands = new HandFeeding(), MouthAlone = new MouthFeeding();

    /// Hands eat what they hold; a mouth alone eats where food lies.
    internal static IFeeding Of(Agent agent) => SpeciesTable.Of(agent.Species).Abilities.HasFlag(Ability.Hands) ? WithHands : MouthAlone;

    internal static ActivityDef EatDef(Func<World, Agent, Eat, Verb, Verb> offer) => new ActivityDef<Eat>("eat")
    {
        Refuse = Refusal,
        Begin = (world, e, events) => Of(world.Agent(e.Who)).Begin(world, world.Agent(e.Who), e, events),
        Minute = (world, agent, d, events) => Of(agent).Minute(world, agent, d, events),
        End = (world, agent, d, events) => Of(agent).End(world, agent, d, events),
        Holds = Hold.Busy,
        Page = _ => "eat",
        Offer = offer,
    };

    internal static ActivityDef DrinkDef() => new ActivityDef<Drink>("drink")
    {
        Refuse = Refusal,
        Begin = (world, d, events) => Of(world.Agent(d.Who)).Begin(world, world.Agent(d.Who), d, events),
        Minute = (world, agent, d, events) => Of(agent).Minute(world, agent, d, events),
        End = (world, agent, d, events) => Of(agent).End(world, agent, d, events),
        Holds = Hold.Busy,
        Page = _ => "drink",
    };

    /// Its mouth first, the same refusal for every body (Crippled.ToEat), then what its gut takes, then its feeding's.
    public static Refusal? Refusal(World world, Eat eat)
    {
        if (eat.Kg <= 0) throw new ArgumentOutOfRangeException(nameof(eat), eat.Kg, "Eat a positive amount");
        var agent = world.Agent(eat.Who);
        return Mouth(world, agent) ?? Gut(agent, eat) ?? Of(agent).Refusal(world, agent, eat);
    }

    public static Refusal? Refusal(World world, Drink drink)
    {
        if (drink.Liters <= 0) throw new ArgumentOutOfRangeException(nameof(drink), drink.Liters, "Drink a positive amount");
        var agent = world.Agent(drink.Who);
        return Mouth(world, agent) ?? Of(agent).Refusal(world, agent, drink);
    }

    public static bool FindsWater(World world, Agent agent) => Of(agent).FindsWater(world, agent);

    static Refusal? Mouth(World world, Agent agent) => Crippled.Refusal(world, agent, Crippled.ToEat(agent.Species));

    /// Forage it grazes off a pool, meat off a carcass or body, its diet's foods from a store, any food it holds.
    static Refusal? Gut(Agent agent, Eat eat) => eat.From is not { } from
        ? Items.Resources[eat.Food].Category == ResourceCategory.Food ? null : new($"{Names.Cap(Names.Of(eat.Food))} is not food")
        : from.Kind switch
    {
        LocationFeatureKind.Pool => Fauna.Grazes(agent.Species).Contains(eat.Food) ? null
            : new(Fauna.Grazes(agent.Species).Count == 0 ? "its gut takes no forage: it grazes nothing" : $"it does not graze {Names.Of(eat.Food)}", Never: Fauna.Grazes(agent.Species).Count == 0),
        LocationFeatureKind.Carcass or LocationFeatureKind.Body => Fauna.Eats(agent.Species).Contains(Resource.RawMeat) ? null
            : new("its gut takes no meat", Never: true),
        LocationFeatureKind.Pile or LocationFeatureKind.Cache or LocationFeatureKind.Fire or LocationFeatureKind.Rack
            or LocationFeatureKind.Agent or LocationFeatureKind.Shelter or LocationFeatureKind.Track or LocationFeatureKind.Trodden
            or LocationFeatureKind.Bedding or LocationFeatureKind.Snare => Fauna.Eats(agent.Species).Contains(eat.Food) ? null
            : new(Fauna.Eats(agent.Species).Count == 0 ? "its gut takes none of it" : $"it does not eat {Names.Of(eat.Food)}", Never: Fauna.Eats(agent.Species).Count == 0),
    };
}
