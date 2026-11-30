namespace Survival;

/// What the body itself produces; event-only effects (fear, fever, sprains) arrive with events, as new rows.
public enum EffectKind
{
    Shivering, Hypothermia, Frostbite, Hyperthermia, Sweating,
    Wet, Bloody,
    Pain, Dazed, Shock,
    // Appended: saves write the kind as its number.
    Asleep, WellFed, Dirty, Nauseous, Fever,
}

/// An ongoing process on a body. Distinct from tissue damage: stopping a bleed does not mend the leg.
public sealed class BodyEffect
{
    public required EffectKind Kind { get; init; }
    public double Severity { get; set; }
    /// Latches once severity passes the definition's threshold, even by worsening; such effects fade to a floor, never away, until treated.
    public bool RequiresTreatment { get; set; }
}

public enum EffectHolder { Body, Item }

public readonly record struct HeldEffect(EffectKind Kind, double Severity, bool RequiresTreatment);

/// What a step's exposure does to one effect: a level sets it (zero removes), anything else worsens it to at least the severity.
public readonly record struct EffectDrive(EffectKind Kind, double Severity, bool IsLevel = false)
{
    public static EffectDrive Worsen(EffectKind kind, double severity) => new(kind, severity);
    public static EffectDrive Level(EffectKind kind, double severity) => new(kind, severity, IsLevel: true);
}

public sealed record EffectDef(double SeverityPerHour, double? TreatmentAboveSeverity, double CoreTempFPerHour,
    IReadOnlyList<(BodyFunction Function, double Delta)> BodyFunctions, double MetabolicHeatDelta = 0, double HealingDelta = 0,
    double? HungerFreeHours = null, NauseaDef? Nausea = null, double WaterMlPerHour = 0)
{
    public required IReadOnlyList<EffectHolder> Holders { get; init; }
}

/// Nauseous only: effects.json's comment says what each number does.
public sealed record NauseaDef(double GoingOffDecayLevel, double ChanceAtSpoiled, double OnsetSeverity, double StomachLostLevel, double WaterLostMl,
    double RefusesEatingAbove);

public static class Effects
{
    internal const double TreatmentFloorPct = 0.05;

    static readonly IReadOnlyDictionary<EffectKind, EffectDef> Defs = Content.Tables.Effects;

    static EffectDef DefOf(EffectKind kind) => DefOf(Defs, kind);

    static EffectDef DefOf(IReadOnlyDictionary<EffectKind, EffectDef> defs, EffectKind kind) =>
        defs.TryGetValue(kind, out var def) ? def : throw new KeyNotFoundException($"No definition for effect {kind}");

    /// The one pure effects step (emergent-world-design.md §3.3): the fade over the minutes, then each drive, in order.
    public static IReadOnlyList<HeldEffect> Next(EffectHolder holder, IReadOnlyList<HeldEffect> effects, IReadOnlyList<EffectDrive> drives, int minutes) =>
        Next(Defs, holder, effects, drives, minutes);

    internal static IReadOnlyList<HeldEffect> Next(IReadOnlyDictionary<EffectKind, EffectDef> defs, EffectHolder holder,
        IReadOnlyList<HeldEffect> effects, IReadOnlyList<EffectDrive> drives, int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        foreach (var e in effects) Check(defs, holder, e.Kind);
        foreach (var d in drives) Check(defs, holder, d.Kind);
        var next = new List<HeldEffect>(effects.Count + drives.Count);
        if (minutes > 0)
        {
            foreach (var e in effects)
            {
                double floor = e.RequiresTreatment ? Math.Min(TreatmentFloorPct, e.Severity) : 0;
                double severity = Math.Clamp(e.Severity + DefOf(defs, e.Kind).SeverityPerHour / 60 * minutes, floor, 1);
                if (severity > 0) next.Add(e with { Severity = severity });
            }
        }
        else next.AddRange(effects);
        foreach (var d in drives) Drive(defs, next, d);
        return next;
    }

    static void Check(IReadOnlyDictionary<EffectKind, EffectDef> defs, EffectHolder holder, EffectKind kind)
    {
        if (!DefOf(defs, kind).Holders.Contains(holder)) throw new ArgumentException($"Effect {kind} does not apply to a {holder}");
    }

    static void Drive(IReadOnlyDictionary<EffectKind, EffectDef> defs, List<HeldEffect> effects, EffectDrive drive)
    {
        double severity = ClampSeverity(drive.Severity);
        int i = effects.FindIndex(e => e.Kind == drive.Kind);
        bool NeedsTreatment(double s) => DefOf(defs, drive.Kind).TreatmentAboveSeverity is double above && s > above;
        if (i < 0)
        {
            if (severity > 0) effects.Add(new HeldEffect(drive.Kind, severity, NeedsTreatment(severity)));
            return;
        }
        var held = effects[i];
        if (drive.IsLevel && severity <= 0) { effects.RemoveAt(i); return; }
        double now = drive.IsLevel ? severity : Math.Max(held.Severity, severity);
        effects[i] = new HeldEffect(drive.Kind, now, held.RequiresTreatment || NeedsTreatment(now));
    }

    public static double Severity(IReadOnlyList<HeldEffect> effects, EffectKind kind)
    {
        foreach (var e in effects) if (e.Kind == kind) return e.Severity;
        return 0;
    }

    static double ClampSeverity(double severity) => double.IsNaN(severity)
        ? throw new ArgumentOutOfRangeException(nameof(severity), "Effect severity is NaN")
        : Math.Clamp(severity, 0, 1);

    public static double Severity(BodyState body, EffectKind kind) =>
        body.Effects.FirstOrDefault(e => e.Kind == kind)?.Severity ?? 0;

    public static bool Has(BodyState body, EffectKind kind) => body.Effects.Any(e => e.Kind == kind);

    /// Starts or worsens an effect: the worse wins. The order injuries land in changes nothing.
    public static void Add(BodyState body, EffectKind kind, double severity) => Step(body, [EffectDrive.Worsen(kind, severity)], 0);

    /// For effects whose severity is a level that rises and falls (wetness, blood on you). Zero removes.
    public static void Set(BodyState body, EffectKind kind, double severity) => Step(body, [EffectDrive.Level(kind, severity)], 0);

    public static void Decay(BodyState body, int minutes) => Step(body, [], minutes);

    public static void Step(BodyState body, IReadOnlyList<EffectDrive> drives, int minutes)
    {
        var held = new HeldEffect[body.Effects.Count];
        for (int i = 0; i < held.Length; i++) held[i] = new(body.Effects[i].Kind, body.Effects[i].Severity, body.Effects[i].RequiresTreatment);
        var next = Next(EffectHolder.Body, held, drives, minutes);
        body.Effects.Clear();
        foreach (var e in next) body.Effects.Add(new BodyEffect { Kind = e.Kind, Severity = e.Severity, RequiresTreatment = e.RequiresTreatment });
    }

    /// Content checks the row carries it, so the ! cannot throw.
    internal static double WellFedAfterHours => DefOf(EffectKind.WellFed).HungerFreeHours!.Value;

    internal static NauseaDef Nausea => DefOf(EffectKind.Nauseous).Nausea!;

    public static double SeverityPerHour(EffectKind kind) => DefOf(kind).SeverityPerHour;

    public static double CoreTempFPerHour(BodyState body) => body.Effects.Sum(e => DefOf(e.Kind).CoreTempFPerHour * e.Severity);

    public static double MetabolicHeatFactor(BodyState body) => 1 + body.Effects.Sum(e => DefOf(e.Kind).MetabolicHeatDelta * e.Severity);

    public static double HealingFactor(BodyState body) => 1 + body.Effects.Sum(e => DefOf(e.Kind).HealingDelta * e.Severity);

    public static double WaterLossMlPerHour(BodyState body) => -body.Effects.Sum(e => DefOf(e.Kind).WaterMlPerHour * e.Severity);
}
