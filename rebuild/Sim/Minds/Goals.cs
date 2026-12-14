namespace Survival;

public static class Goals
{
    public static Goal Of(Stat stat) => stat switch
    {
        Stat.Warmth => Goal.Warmth,
        Stat.Water => Goal.Water,
        Stat.Food => Goal.Food,
        Stat.Rest => Goal.Rest,
        Stat.Dirty => Goal.Dirty,
        Stat.Health => Goal.Health,
        Stat.Company => Goal.Company,
    };

    /// The stat a goal sees to: a body's own, never an asked one's.
    public static Stat? StatOf(Goal goal) => !goal.Asked && goal.Kind <= GoalKind.Company ? (Stat)goal.Kind : null;
}
