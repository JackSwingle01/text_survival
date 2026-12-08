namespace Survival.Tests;

/// What an animal is seen doing: every choice its mind makes (Fauna.Decide) reads as one of four words.
public class SeenActivityTests
{
    static readonly AgentId A = new(7);

    public static TheoryData<Activity, SeenActivity> Choices => new()
    {
        { new Rest(A), SeenActivity.Resting },
        { new Wait(A), SeenActivity.Resting },
        { TestKit.Grazing(A, new TileId(1, 1)), SeenActivity.Grazing },
        { TestKit.Feeding(A, new TileId(1, 1)), SeenActivity.Grazing },
        { new Drink(A), SeenActivity.Grazing },
        { new Hunt(A, new AgentId(8)), SeenActivity.Hunting },
        { new Travel(A, Direction.North), SeenActivity.Traveling },
    };

    [Theory]
    [MemberData(nameof(Choices))]
    public void EveryAnimalChoice_ReadsAsOneWord(Activity choice, SeenActivity word) =>
        Assert.Equal(word, Fauna.ActivityOf(new AnimalMind { Memory = new NativeMemory(), Choice = choice }));

    /// A flight is a Travel.
    [Fact]
    public void Fleeing_ReadsTraveling() =>
        Assert.Equal(SeenActivity.Traveling, Fauna.ActivityOf(new AnimalMind { Memory = new NativeMemory(), Choice = new Travel(A, Direction.South), Steps = [new PlanStep(StepVerb.Flee, new TileId(1, 1))] }));

    [Fact]
    public void AnAnimalThatHasNotYetDecided_ReadsNothing() => Assert.Null(Fauna.ActivityOf(new AnimalMind { Memory = new NativeMemory() }));
}
