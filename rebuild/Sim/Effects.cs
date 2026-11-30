namespace Survival;

/// What the body itself produces; event-only effects (fear, fever, sprains) arrive with events, as new rows.
public enum EffectKind
{
    Shivering, Hypothermia, Hyperthermia, Sweating,
    Wet, Bloody,
    Pain, Dazed, Shock,
    // Appended: saves write the kind as its number.
    Asleep, WellFed, Dirty, Nauseous, Fever, Eased, Nourished,
    Sore, Stiff,
    Cough, Soothed,
}

/// An ongoing process on a body. Distinct from tissue damage: stopping a bleed does not mend the leg.
public sealed class BodyEffect
{
    public required EffectKind Kind { get; init; }
    public double Severity { get; set; }
    /// Latches once severity passes the definition's threshold, even by worsening; such effects fade to a floor, never away, until treated.
    public bool RequiresTreatment { get; set; }
    /// A draught's effect holds its severity this long, then ends (Effects.Give); null for every other effect.
    public double? MinutesLeft { get; set; }
}

public enum EffectHolder { Body, Item }

public readonly record struct HeldEffect(EffectKind Kind, double Severity, bool RequiresTreatment, double? MinutesLeft = null);

/// What a step's exposure does to one effect: a level sets it (zero removes), anything else worsens it to at least the severity.
public readonly record struct EffectDrive(EffectKind Kind, double Severity, bool IsLevel = false)
{
    public static EffectDrive Worsen(EffectKind kind, double severity) => new(kind, severity);
    public static EffectDrive Level(EffectKind kind, double severity) => new(kind, severity, IsLevel: true);
}

public sealed record EffectDef(double SeverityPerHour, double? TreatmentAboveSeverity, double CoreTempFPerHour,
    IReadOnlyList<(BodyFunction Function, double Delta)> BodyFunctions, double MetabolicHeatDelta = 0, double HealingDelta = 0,
    double? HungerFreeHours = null, NauseaDef? Nausea = null, double WaterMlPerHour = 0, double RestingFadeFactor = 1,
    IReadOnlyDictionary<EffectKind, double>? BodyFunctionsMaskLevels = null, IReadOnlyDictionary<EffectKind, double>? CoreTempMaskLevels = null,
    IReadOnlyDictionary<EffectKind, double>? FadeFactors = null)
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
    public static IReadOnlyList<HeldEffect> Next(EffectHolder holder, IReadOnlyList<HeldEffect> effects, IReadOnlyList<EffectDrive> drives, int minutes, bool atRest = false) =>
        Next(Defs, holder, effects, drives, minutes, atRest);

    internal static IReadOnlyList<HeldEffect> Next(IReadOnlyDictionary<EffectKind, EffectDef> defs, EffectHolder holder,
        IReadOnlyList<HeldEffect> effects, IReadOnlyList<EffectDrive> drives, int minutes, bool atRest = false)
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
                var def = DefOf(defs, e.Kind);
                double perHour = def.SeverityPerHour * (atRest ? def.RestingFadeFactor : 1);
                double severity = Math.Clamp(e.Severity + perHour / 60 * minutes, floor, 1);
                double? left = e.MinutesLeft - minutes;
                if (severity > 0 && !(left <= 0)) next.Add(e with { Severity = severity, MinutesLeft = left });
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
        effects[i] = held with { Severity = now, RequiresTreatment = held.RequiresTreatment || NeedsTreatment(now) };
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

    /// A draught's effect: at least this strong for at least this long, then gone.
    public static void Give(BodyState body, EffectKind kind, double severity, double minutes)
    {
        Add(body, kind, severity);
        var e = body.Effects.First(x => x.Kind == kind);
        e.MinutesLeft = Math.Max(e.MinutesLeft ?? 0, minutes);
    }

    public static double HoursLeft(BodyState body, EffectKind kind) => (body.Effects.FirstOrDefault(e => e.Kind == kind)?.MinutesLeft ?? 0) / 60;

    /// For effects whose severity is a level that rises and falls (wetness, blood on you). Zero removes.
    public static void Set(BodyState body, EffectKind kind, double severity) => Step(body, [EffectDrive.Level(kind, severity)], 0);

    public static void Decay(BodyState body, int minutes, bool atRest = false) => Step(body, [], minutes, atRest);

    public static void Step(BodyState body, IReadOnlyList<EffectDrive> drives, int minutes, bool atRest = false)
    {
        var held = new HeldEffect[body.Effects.Count];
        for (int i = 0; i < held.Length; i++) held[i] = new(body.Effects[i].Kind, body.Effects[i].Severity, body.Effects[i].RequiresTreatment, body.Effects[i].MinutesLeft);
        var next = Next(EffectHolder.Body, held, drives, minutes, atRest);
        body.Effects.Clear();
        foreach (var e in next) body.Effects.Add(new BodyEffect { Kind = e.Kind, Severity = e.Severity, RequiresTreatment = e.RequiresTreatment, MinutesLeft = e.MinutesLeft });
    }

    /// Content checks the row carries it, so the ! cannot throw.
    internal static double WellFedAfterHours => DefOf(EffectKind.WellFed).HungerFreeHours!.Value;

    internal static NauseaDef Nausea => DefOf(EffectKind.Nauseous).Nausea!;

    public static double SeverityPerHour(EffectKind kind) => DefOf(kind).SeverityPerHour;

    public static double CoreTempFPerHour(BodyState body) => body.Effects.Sum(e => DefOf(e.Kind).CoreTempFPerHour * e.Severity * CoreTempPct(body, e.Kind));

    /// What is left of an effect's body-function losses under the effects that mask them (Eased on Pain).
    internal static double BodyFunctionsPct(BodyState body, EffectKind kind) => MaskedPct(body, kind, masksCoreTemp: false);

    static double CoreTempPct(BodyState body, EffectKind kind) => MaskedPct(body, kind, masksCoreTemp: true);

    static double MaskedPct(BodyState body, EffectKind kind, bool masksCoreTemp)
    {
        double masked = 0;
        foreach (var m in body.Effects)
            if ((masksCoreTemp ? DefOf(m.Kind).CoreTempMaskLevels : DefOf(m.Kind).BodyFunctionsMaskLevels) is { } levels && levels.TryGetValue(kind, out double level))
                masked += level * m.Severity;
        return Math.Max(0, 1 - masked);
    }

    /// How many times faster an effect fades under the effects that speed it (Soothed on Cough), each scaled by its severity.
    internal static double FadeFactor(BodyState body, EffectKind kind)
    {
        double factor = 1;
        foreach (var m in body.Effects)
            if (DefOf(m.Kind).FadeFactors is { } factors && factors.TryGetValue(kind, out double f))
                factor *= 1 + (f - 1) * m.Severity;
        return factor;
    }

    public static bool IsBenign(EffectKind kind) => DefOf(kind) is { HealingDelta: > 0 } or { BodyFunctionsMaskLevels.Count: > 0 } or { CoreTempMaskLevels.Count: > 0 }
        or { FadeFactors.Count: > 0 };

    internal static bool ActsOn(BodyState body, EffectKind kind)
    {
        var def = DefOf(kind);
        return def.BodyFunctionsMaskLevels?.Keys.Any(k => Has(body, k)) == true || def.CoreTempMaskLevels?.Keys.Any(k => Has(body, k)) == true
            || def.FadeFactors?.Keys.Any(k => Has(body, k)) == true
            || def.HealingDelta > 0 && (!Body.IsWhole(body) || body.BloodPct < 1);
    }

    public static double MetabolicHeatFactor(BodyState body) => 1 + body.Effects.Sum(e => DefOf(e.Kind).MetabolicHeatDelta * e.Severity);

    public static double HealingFactor(BodyState body) => 1 + body.Effects.Sum(e => DefOf(e.Kind).HealingDelta * e.Severity);

    public static double WaterLossMlPerHour(BodyState body) => -body.Effects.Sum(e => DefOf(e.Kind).WaterMlPerHour * e.Severity);
}
