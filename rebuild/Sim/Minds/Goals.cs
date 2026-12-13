namespace Survival;

/// GLOSSARY: Goal. A stat's goal has the stat's number. Within a priority goals rank in the ladder's order, Priorities.Ladder.
public enum Goal
{
    Warmth = Stat.Warmth,
    Water = Stat.Water,
    Food = Stat.Food,
    Rest = Stat.Rest,
    Dirty = Stat.Dirty,
    Health = Stat.Health,
    Company = Stat.Company,
    Job,
    Kit,
}

public static class Goals
{
    public static Goal Of(Stat stat) => (Goal)stat;

    /// The stat a goal sees to; none for the job or the kit.
    public static Stat? StatOf(Goal goal) => goal is Goal.Job or Goal.Kit ? null : (Stat)goal;
}
