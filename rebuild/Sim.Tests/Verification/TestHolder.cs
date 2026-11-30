using Survival;

namespace Survival.Tests.Verification;

/// One holder of effects under test, so the same laws check every kind: a body through its own calls (Effects.Add, Set
/// and Decay), an item through the kernel against Gens.ItemDefs.
public sealed class TestHolder
{
    public EffectHolder Kind { get; }
    public BodyState? Body { get; }
    IReadOnlyList<HeldEffect> item = [];

    public TestHolder(EffectHolder kind)
    {
        Kind = kind;
        if (kind == EffectHolder.Body) Body = BodyState.BaselineHuman();
    }

    public TestHolder(BodyState body) { Kind = EffectHolder.Body; Body = body; }

    public IReadOnlyList<HeldEffect> Effects => Body != null
        ? Body.Effects.Select(e => new HeldEffect(e.Kind, e.Severity, e.RequiresTreatment)).ToList()
        : item;

    public double Severity(EffectKind kind) => Body != null ? Survival.Effects.Severity(Body, kind) : Survival.Effects.Severity(item, kind);

    public bool Has(EffectKind kind) => Body != null ? Survival.Effects.Has(Body, kind) : item.Any(e => e.Kind == kind);

    public void Add(EffectKind kind, double severity)
    {
        if (Body != null) Survival.Effects.Add(Body, kind, severity);
        else StepItem([EffectDrive.Worsen(kind, severity)], 0);
    }

    public void Set(EffectKind kind, double severity)
    {
        if (Body != null) Survival.Effects.Set(Body, kind, severity);
        else StepItem([EffectDrive.Level(kind, severity)], 0);
    }

    public void Decay(int minutes)
    {
        if (Body != null) Survival.Effects.Decay(Body, minutes);
        else StepItem([], minutes);
    }

    void StepItem(IReadOnlyList<EffectDrive> drives, int minutes) => item = Survival.Effects.Next(Gens.ItemDefs, EffectHolder.Item, item, drives, minutes);

    public override string ToString() => Kind.ToString();
}
