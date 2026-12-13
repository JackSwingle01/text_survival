namespace Survival;

/// What a new game starts from: the world's seed, how many people made it to the camp with the player, and the season
/// it opens in. The defaults are the game's own start: one companion, in summer.
public sealed record GameStart(int Seed, int AtCamp = GameStart.Companions, Season Season = Season.Summer)
{
    public const int Companions = 1, MostAtCamp = 10;

    public int AtCamp { get; } = AtCamp is >= 0 and <= MostAtCamp ? AtCamp
        : throw new ArgumentOutOfRangeException(nameof(AtCamp), AtCamp, $"From none to {MostAtCamp} people start at the camp");

    public Season Season { get; } = Enum.IsDefined(Season) ? Season : throw new ArgumentOutOfRangeException(nameof(Season), Season, "No such season");
}
