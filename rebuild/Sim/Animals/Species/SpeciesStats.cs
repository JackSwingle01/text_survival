namespace Survival;

/// The hours a species is about, as a share at each minute (Fauna.ActivityPct).
public enum ActivityPattern { Diurnal, Crepuscular, Nocturnal, Midday }

[Flags]
public enum Ability { None = 0, Flies = 1 << 0, Climbs = 1 << 1, Digs = 1 << 2, Strong = 1 << 3, Hands = 1 << 4 }

public enum Role { Human, Prey, DangerousPrey, Predator, Scavenger }

public sealed record Temperament(double Base, double PerMember, double HungryAt, double StarvingAt, double HungerBonus, double DefendBonus, double Cap);

public sealed record SpeciesStats(
    BodyKind Body, double WeightKg, double FatPct, double MusclePct,
    Role Role,
    double AttackDamage, DamageType AttackType,
    double Threat, double Boldness, double Cohesion,
    /// How well it must think of another (Opinion.Of) to count it as company: its herd, its side, its cohesion.
    double CompanyLine,
    int MoveAllowanceM,
    double ReachM,
    Temperament Temperament,
    SpeciesBehavior Behavior,
    Diet Diet,
    IReadOnlyList<Fodder> Grazes,
    Motion Motion,
    double GrazeKcalPerMinute,
    /// Giving ground with the enemy in reach, it strikes instead of backing off at this resolve or above.
    double StrikeBackResolve,
    double ChaseLimitSeconds,
    double SleepHoursPerDay,
    double TiredOnsetHours,
    double TiredFullHours,
    ActivityPattern Activity,
    FatRange? AutumnFatPct,
    PersonBuild? Female,
    double SmellFactor,
    double BaseScent,
    double DarkSightPct,
    InjuryHealing Healing,
    int? FlightMinutesPerTile = null,
    double PerceptionFactor = 1,
    double StealthFactor = 1,
    Ability Abilities = Ability.None,
    IReadOnlyDictionary<Resource, double>? SpecialYieldsKg = null)
{
    public bool IsAnimal => Role != Role.Human;
    public bool IsSkittish => Role == Role.Prey || (Role == Role.Scavenger && WeightKg < SmallGameKg);
    public bool IsSmallGame => IsSmallGameBy(Role, WeightKg);
    public static bool IsSmallGameBy(Role role, double weightKg) => role == Role.Prey && weightKg < SmallGameKg;

    public const double SmallGameKg = 20;
}

/// See documentation/rebuild/2026-11-21-species-stats-research.md §5. EnduranceSpeedMps is the pace held for twenty minutes or more;
/// BurstPct is the share of the sprint reserve one strike, dodge or shove takes.
public readonly record struct Motion(double TopSpeedMps, double EnduranceSpeedMps, double SprintSeconds, double RunCostJPerKgM, double BurstPct);

public sealed record PersonBuild(double WeightKg, double FatPct, double MusclePct, double TopSpeedMps, double EnduranceSpeedMps, FatRange AutumnFatPct);

public sealed record FatRange(double Min, double Max);
