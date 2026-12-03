namespace Survival.Tests;

/// What a herd is seen doing: every choice its mind makes (Fauna.Decide) reads as one of four words.
public class HerdActivityTests
{
    static readonly AgentId A = new(7);

    public static TheoryData<Activity, HerdActivity> Choices => new()
    {
        { new Rest(A), HerdActivity.Resting },
        { new Wait(A), HerdActivity.Resting },
        { new Graze(A), HerdActivity.Grazing },
        { new Feed(A), HerdActivity.Grazing },
        { new Watering(A), HerdActivity.Grazing },
        { new Hunt(A, new AgentId(8)), HerdActivity.Hunting },
        { new Travel(A, Direction.North), HerdActivity.Traveling },
    };

    [Theory]
    [MemberData(nameof(Choices))]
    public void EveryHerdChoice_ReadsAsOneWord(Activity choice, HerdActivity word) =>
        Assert.Equal(word, Fauna.ActivityOf(new HerdMind { Choice = choice }));

    /// A flight is a Travel, mid-bout of grazing or not.
    [Fact]
    public void Fleeing_ReadsTraveling() =>
        Assert.Equal(HerdActivity.Traveling, Fauna.ActivityOf(new HerdMind { Choice = new Travel(A, Direction.South), Grazing = true, FleeFrom = new TileId(1, 1) }));

    [Fact]
    public void AHerdThatHasNotYetDecided_ReadsNothing() => Assert.Null(Fauna.ActivityOf(new HerdMind()));
}
