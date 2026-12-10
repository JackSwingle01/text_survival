using System.Text.Json.Serialization;

namespace Survival;

[JsonConverter(typeof(JsonStringEnumConverter<InjuryKind>))]
public enum InjuryKind { Cut, Puncture, Burn, Bruise, Fracture, Internal, Frostbite }

/// Where on its region an injury is; Whole is the region itself (head, chest, abdomen, a torso).
[JsonConverter(typeof(JsonStringEnumConverter<InjurySite>))]
public enum InjurySite { Whole, Hand, Forearm, UpperArm, Foot, Shin, Thigh }

/// GLOSSARY, Injury: condition taken from each tissue reached, by name. Internal harm is one per region, with no site.
/// Changed only through its region, which keeps its tissues' conditions in step (Region.Record, Region.Mend).
public sealed class Injury
{
    [JsonInclude] public InjuryKind Kind { get; internal set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public InjurySite? Site { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WoundMaker? Maker { get; init; }
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cause? By { get; internal set; }
    /// The minute its latest blow landed (DamageResult.StampLanded) or frostbite broke the skin (Body.Tick); else null.
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Dealt { get; internal set; }
    readonly Dictionary<string, double> damage = [];
    public IReadOnlyDictionary<string, double> Damage { get => damage; init => damage = new(value); }
    /// Of a full bleed (GLOSSARY, Bleeding), set when the blow lands; it clots on its own.
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double BleedingLevel { get; internal set; }
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dressed? Dressed { get; internal set; }
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double InfectionLevel { get; internal set; }

    /// Skin broken by a cut, a puncture, a burn or frostbite, until its skin damage falls to OpenSkinLevel.
    [JsonIgnore]
    public bool IsOpen => Kind is InjuryKind.Cut or InjuryKind.Puncture or InjuryKind.Burn or InjuryKind.Frostbite
        && damage.TryGetValue("Skin", out double skin) && skin > OpenSkinLevel;
    [JsonIgnore] public bool IsHealed => damage.Count == 0 && BleedingLevel <= 0;
    [JsonIgnore] public bool Festers => InfectionLevel > Infection.FesterAboveLevel;

    public const double OpenSkinLevel = 0.01;

    internal void Bleed(double level) => BleedingLevel = Math.Min(1, BleedingLevel + level);

    internal void Clot(double minutes, double wearFactor)
    {
        BleedingLevel = Bleeding.LevelIn(this, minutes / 60, wearFactor);
        if (Dressed is { } d) Dressed = d.MinutesLeft > minutes * wearFactor ? d with { MinutesLeft = d.MinutesLeft - minutes * wearFactor } : null;
    }

    internal void Dress(double bleedingLevel, double infectionLevel, Dressed? dressed)
    {
        BleedingLevel = bleedingLevel;
        InfectionLevel = infectionLevel;
        Dressed = dressed;
    }

    internal void Add(string tissue, double lost) => damage[tissue] = damage.GetValueOrDefault(tissue) + lost;

    /// Lowers its damage to one tissue by up to conditionDelta and returns how much; a tissue left whole is dropped. Not while it festers.
    internal double Lower(string tissue, double conditionDelta)
    {
        if (Festers || !damage.TryGetValue(tissue, out double d)) return 0;
        if (conditionDelta >= d - Tissue.DestroyedResidueLevel)
        {
            damage.Remove(tissue);
            return d;
        }
        damage[tissue] = d - conditionDelta;
        return conditionDelta;
    }
}

/// A dressing on an injury: what it is, and the minutes it has left while dry (Remedies.WearFactor).
public sealed record Dressed(Resource Remedy, double MinutesLeft);
