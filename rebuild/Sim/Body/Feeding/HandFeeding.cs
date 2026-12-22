namespace Survival;

/// A body with hands eats what it holds and drinks from its pack or open water (Work's meal and drink): food lying on
/// the ground is taken up first, a carcass butchered first, and forage gathered first.
internal sealed class HandFeeding : IFeeding
{
    public Refusal? Refusal(World world, Agent agent, Eat eat) => eat.From is { } from
        ? new(from.Kind switch
        {
            LocationFeatureKind.Carcass or LocationFeatureKind.Body => "butcher it first: hands eat what they hold",
            LocationFeatureKind.Pool => "forage for it first: hands eat what they hold",
            LocationFeatureKind.Pile or LocationFeatureKind.Cache or LocationFeatureKind.Fire or LocationFeatureKind.Rack => "take it up first: hands eat what they hold",
            LocationFeatureKind.Agent or LocationFeatureKind.Shelter or LocationFeatureKind.Track or LocationFeatureKind.Trodden
                or LocationFeatureKind.Bedding or LocationFeatureKind.Snare or LocationFeatureKind.Grave => "nothing to eat there",
        }, Never: true)
        : Work.Refusal(world, eat);

    public Refusal? Refusal(World world, Agent agent, Drink drink) =>
        !FindsWater(world, agent) && Stations.SnowToMelt(world, agent.Tile) ? new("melt it first: hands drink only water", Never: true) : Work.Refusal(world, drink);

    public bool WhereItLies => false;

    public bool FindsWater(World world, Agent agent) =>
        Items.PackOf(agent) is { } pack && Items.Have(pack, Resource.Water) > 0 || Work.CanDrinkHere(world, agent.Tile);

    Begun IFeeding.Begin(World world, Agent agent, Activity act, List<WorldEvent> events) => new(Work: act switch
    {
        Eat e => Work.Begin(world, e, events),
        Drink d => Work.Begin(world, d, events),
        _ => throw new NotSupportedException($"{act.GetType().Name} is not eating or drinking"),
    });

    StopReason? IFeeding.Minute(World world, Agent agent, Doing d, List<WorldEvent> events) =>
        d.Work is { } s ? Work.Minute(world, agent, s, events) : null;

    void IFeeding.End(World world, Agent agent, Doing d, List<WorldEvent> events)
    {
        if (d.Work is { } s) Work.End(world, agent, s, events);
    }
}
