using System.Text.Json.Serialization;

namespace Survival;

/// GLOSSARY: Stat. Each is a goal on the ladder, at the same number as its Goal.
public enum Stat { Warmth, Water, Food, Rest, Dirty, Health, Company }

public readonly record struct StatPriorities(Priority Warmth, Priority Water, Priority Food, Priority Rest, Priority Dirty = Priority.None, Priority Health = Priority.None,
    Priority Company = Priority.None)
{
    public Priority this[Stat stat] => stat switch
    {
        Stat.Warmth => Warmth,
        Stat.Water => Water,
        Stat.Food => Food,
        Stat.Rest => Rest,
        Stat.Dirty => Dirty,
        Stat.Health => Health,
        Stat.Company => Company,
    };

    [JsonIgnore] public Priority Worst => new[] { Warmth, Water, Food, Rest, Dirty, Health, Company }.Max();
}
