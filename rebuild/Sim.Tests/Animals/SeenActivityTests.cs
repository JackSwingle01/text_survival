namespace Survival.Tests;

/// What an animal is seen doing: every choice its mind makes (Fauna.Decide) reads by its activity's declaration, as a
/// person's does (ActivityDef.SeenAs), and is kept between one activity's end and its next decision.
public class SeenActivityTests
{
    static readonly AgentId A = new(7);
    static readonly World W = TestWorlds.Bare(17);

    public static TheoryData<Activity, SeenActivity> Choices => new()
    {
        { new Rest(A), SeenActivity.Resting },
        { new Wait(A), SeenActivity.Resting },
        { TestKit.Grazing(A, new TileId(1, 1)), SeenActivity.Grazing },
        { TestKit.Feeding(A, new TileId(1, 1)), SeenActivity.Eating },
        { new Drink(A), SeenActivity.Drinking },
        { new Hunt(A, new AgentId(8)), SeenActivity.Hunting },
        { new Travel(A, Direction.North), SeenActivity.Traveling },
    };

    [Theory]
    [MemberData(nameof(Choices))]
    public void EveryAnimalChoice_ReadsAsOneWord(Activity choice, SeenActivity word) => Assert.Equal(word, Activities.Of(choice).SeenAs(W, choice));

    /// Between its activities a herd still reads by what it chose: seen in that minute, it does not blink to nothing.
    [Fact]
    public void AHerdBetweenActivities_ReadsByItsLastChoice()
    {
        var w = TestWorlds.New(17);
        var me = w.Agent(AgentId.Player);
        var lead = w.Agent(Agents.SpawnGroup(w, Species.Caribou, me.Tile, 3)[0]);
        Fauna.MindOf(lead).Choice = TestKit.Grazing(lead.Id, me.Tile);
        lead.Doing = null;
        Assert.Equal(SeenActivity.Grazing, Memories.Seen(w, me).Single(s => s.Key == lead.Id).Value.Activity);
    }
}
