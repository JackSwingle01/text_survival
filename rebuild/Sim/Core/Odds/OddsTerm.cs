namespace Survival;

public readonly record struct OddsTerm(string Factor, OddsOp Op, double Value)
{
    public static OddsTerm Add(string factor, double pct) => new(factor, OddsOp.Add, pct);
    public static OddsTerm Scale(string factor, double multiplier) => new(factor, OddsOp.Scale, multiplier);
}
