namespace Survival.Tests;

/// What a herd is seen doing: every choice its mind makes (Fauna.Decide) reads as one of four words.
public class SeenActivityTests
{
    static readonly AgentId A = new(7);

    public static TheoryData<Activity, SeenActivity> Choices => new()
    {
        { new Rest(A), SeenActivity.Resting },
        { new Wait(A), SeenActivity.Resting },
        { new Graze(A), SeenActivity.Grazing },
        { new Feed(A), SeenActivity.Grazing },
        { new Watering(A), SeenActivity.Grazing },
        { new Hunt(A, new AgentId(8)), SeenActivity.Hunting },
        { new Travel(A, Direction.North), SeenActivity.Traveling },
    };

    [Theory]
    [MemberData(nameof(Choices))]
    public void EveryHerdChoice_ReadsAsOneWord(Activity choice, SeenActivity word) =>
        Assert.Equal(word, Fauna.ActivityOf(new AnimalMind { Choice = choice }));

    /// A flight is a Travel, mid-bout of grazing or not.
    [Fact]
    public void Fleeing_ReadsTraveling() =>
        Assert.Equal(SeenActivity.Traveling, Fauna.ActivityOf(new AnimalMind { Choice = new Travel(A, Direction.South), Grazing = true, FleeFrom = new TileId(1, 1) }));

    [Fact]
    public void AHerdThatHasNotYetDecided_ReadsNothing() => Assert.Null(Fauna.ActivityOf(new AnimalMind()));
}
