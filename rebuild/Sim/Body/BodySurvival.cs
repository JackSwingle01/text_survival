namespace Survival;

public enum Precipitation { None, Snow, Rain, Blizzard }

public sealed record SurvivalContext
{
    public double AirTempF { get; init; } = 70;
    public double WindLevel { get; init; }
    public double? FireDryingWindLevel { get; init; }
    /// Radiant heat, °F added to the air. Faded out from the setpoint to a sweat (anyone that hot eases back); a hard cut would bounce the core.
    public double FireBonusF { get; init; }
    /// A carried torch's heat, °F. Not withheld when sweating: you cannot step back from a torch in your hand.
    public double TorchHeatF { get; init; }
    public double ClothingClo { get; init; }
    public double HandsClo { get; init; }
    public double FeetClo { get; init; }
    public double ClothingWeightKg { get; init; }
    /// Resin-sealed gear: keeps rain and wind out, and sweat vapour in.
    public double WaterproofingLevel { get; init; }
    public double OverheadCoverLevel { get; init; }
    public Precipitation Precipitation { get; init; }
    public double PrecipitationPct { get; init; }
    public double GroundWettingPctPerMinute { get; init; }
    /// The bedding's ground protection: 0 awake and on bare ground.
    public double GroundProtectionLevel { get; init; }
    public double BeddingQualityPct { get; init; } = NoBeddingQualityPct;
    public const double NoBeddingQualityPct = 0.3;
    public double ActivityFactor { get; init; } = 1.0;
    public bool IsSleeping { get; init; }
    public bool IsRestingByFire { get; init; }
}

public sealed class SurvivalDelta
{
    public double CoreTempDeltaF, CaloriesDeltaKcal, HydrationDeltaMl, SleepDebtDeltaMinutes, ClothingHeatBufferDeltaPct;
    public double FatBurnedKg, MuscleBurnedKg, BloodHealedPct;
    public double HealDays;
    public double FrostbiteHandsLevel, FrostbiteFeetLevel;
    public List<EffectDrive> Effects { get; } = [];
    public List<DamageInfo> Damage { get; } = [];
}

/// Kept as its terms so "why am I freezing" is answered by the same arithmetic that froze you.
public readonly record struct HeatBalance(
    double MetabolismKcalPerHour, double SensibleLossKcalPerHour, double EvaporativeLossKcalPerHour, double HeatCapacityKcalPerF)
{
    public double DegreesFPerHour =>
        (MetabolismKcalPerHour - SensibleLossKcalPerHour - EvaporativeLossKcalPerHour) / HeatCapacityKcalPerF;
}

public static partial class Body
{
    public const double MaxHydrationMl = 4000;
    public const double MaxCaloriesKcal = 2000;

    /// Gut and glycogen before fat is touched; scales as Kleiber's M^0.75 so a hare's and a mammoth's both last about a day.
    public static double CaloriesCapacityKcal(BodyState body) => MaxCaloriesKcal * Math.Pow(body.WeightKg / BaselineWeightKg, 0.75);

    /// Everything but sweat, which is modelled on its own (a real adult's 4000 total includes it).
    public const double BaseWaterLossMlPerDay = 2500;
    const double SleepWaterLossFactor = 0.7;
    static SpeciesStats Person => SpeciesTable.Of(Species.Human);

    public static double MaxHydrationMlOf(BodyState body) =>
        body.Kind == BodyKind.Human ? MaxHydrationMl : MaxHydrationMl * body.StructuralKg / BaselineStructuralKg;

    static double BaselineStructuralKg => BaselineWeightKg * (1 - BaselineFatPct - BaselineMusclePct);

    public static double WaterLossMlPerMinute(BodyState body, bool sleeping) =>
        BaseWaterLossMlPerDay / 1440 * MaxHydrationMlOf(body) / MaxHydrationMl * (sleeping ? SleepWaterLossFactor : 1.0);

    /// An animal's ProcessLethal, without warmth; sleepFactor is how deep the sleep is where it lies.
    public static void LiveNeeds(BodyState body, Species species, bool sleeping, double sleepFactor, Rng rng)
    {
        var (_, thirst, hunger) = LethalRates(body, species);
        body.HydrationMl = Math.Max(0, body.HydrationMl - WaterLossMlPerMinute(body, sleeping));
        body.SleepDebtMinutes = Math.Max(0, body.SleepDebtMinutes + SleepDebt.DeltaPerMinute(SpeciesTable.Of(species), body.SleepDebtMinutes, sleeping, sleepFactor));
        if (thirst > 0) Damage(body, new DamageInfo(thirst / 60.0, DamageType.Internal, BodyTarget.Brain, By: Thirst), rng);
        if (hunger > 0) Damage(body, new DamageInfo(hunger / 60.0, DamageType.Internal, BodyTarget.Heart, By: Starvation), rng);
    }

    public const double BaseCoreTempF = 98.6;
    public const double SevereHypothermiaThresholdF = 89.6;
    public const double HypothermiaThresholdF = 95.0;
    public const double ShiveringThresholdF = 97.0;
    public const double HyperthermiaThresholdF = 100.0;
    public const double SweatingThresholdF = 99.0;

    public const double KcalPerKgFat = 7700;
    public const double KcalPerKgMuscle = 1320;
    /// Forbes' rule: the muscle share of each kilogram a starving body loses is F₀ / (F₀ + fat kg).
    public const double ForbesConstantKg = 10.4;
    public const double LethalMuscleOfFreshPct = 0.5;

    const double BaseHealingPerHour = 0.1;

    const double ThermalMassFPerKg = 2.0;
    const double MaxSweatMlPerHour = 1000;
    const double ConstrictedGradientF = 14.0; // skin near 29C: the winter state
    const double DilatedGradientF = 2.8;      // skin near 35C: flushed, shedding heat
    const double M2KPerWattPerClo = 0.155;

    /// Skin circulation, 0 shut to 1 open. Constriction ends where shivering starts, dilation where sweating starts, so neither costly response fires while blood alone could cope.
    static double VasomotorTone(double coreF) => coreF < BaseCoreTempF
        ? Math.Clamp(0.5 * (coreF - ShiveringThresholdF) / (BaseCoreTempF - ShiveringThresholdF), 0, 0.5)
        : Math.Clamp(0.5 + 0.5 * (coreF - BaseCoreTempF) / (SweatingThresholdF - BaseCoreTempF), 0.5, 1);

    public static double SkinTemperatureF(double coreF) =>
        coreF - (ConstrictedGradientF + VasomotorTone(coreF) * (DilatedGradientF - ConstrictedGradientF));

    static double FireF(BodyState body, SurvivalContext ctx) => FireBonusTakenF(body, ctx.FireBonusF) + ctx.TorchHeatF;

    /// The share of a fire's radiant heat the body takes (SurvivalContext.FireBonusF): all of it up to the setpoint, none at a sweat.
    internal static double FireBonusTakenF(BodyState body, double fireBonusF) =>
        fireBonusF * Math.Clamp((SweatingThresholdF - body.CoreTempF) / (SweatingThresholdF - BaseCoreTempF), 0, 1);

    /// Wind is counted once, here and in the clothing, never in the air (fit: WindTests). From ISO 9920's still air.
    internal static double ConvectiveCoefficient(SurvivalContext ctx) =>
        StillAirConvective * (1.0 + 3.5 * Math.Max(0, Math.Sqrt(ctx.WindLevel) - Math.Sqrt(StillWindLevel)));

    const double StillAirConvective = 5.0;
    const double StillWindLevel = 0.15 * 2.23694 / Weather.MaxWindMph;

    /// Wind through clothing: linear up to a 45 mph gale (1), past it the square root.
    internal static double ClothingWind(double windLevel) => windLevel <= 1 ? windLevel : Math.Sqrt(windLevel);

    /// In series, as real resistances add: doubling clothing never halves heat loss. 1 clo is comfortable resting at 21C.
    public static double TotalThermalResistance(BodyState body, SurvivalContext ctx)
    {
        double naturalClo = Math.Clamp(ColdResistance(body), 0, 1) * 1.5;
        return (WornClo(body, ctx, ctx.ClothingClo) + naturalClo) * M2KPerWattPerClo + 1.0 / ConvectiveCoefficient(ctx);
    }

    static double WornClo(BodyState body, SurvivalContext ctx, double clo)
    {
        double wetness = Effects.Severity(body, EffectKind.Wet);
        clo *= Math.Clamp(1 - wetness * 0.7, 0.1, 1.0); // soaked layers lose their air
        double sealedLevel = Math.Clamp(ctx.WaterproofingLevel, 0, 1);
        return clo * (1 - Math.Min(MaxWindCutLevel, ClothingWind(ctx.WindLevel) * (1 - sealedLevel) * 0.5));
    }

    const double MaxWindCutLevel = 0.65;

    /// How much colder the wind makes this body feel: the still air taking the same heat, less the air it gets.
    public static double WindFeltF(BodyState body, SurvivalContext ctx)
    {
        double skinF = SkinTemperatureF(body.CoreTempF), airF = ctx.AirTempF + FireF(body, ctx);
        return -(skinF - airF) * (TotalThermalResistance(body, ctx with { WindLevel = 0 }) / TotalThermalResistance(body, ctx) - 1);
    }

    static double InsulationPct(BodyState body, SurvivalContext ctx) =>
        Math.Clamp(1 - (1.0 / ConvectiveCoefficient(ctx)) / TotalThermalResistance(body, ctx), 0, 0.99);

    public static double ComfortTemperatureF(BodyState body, SurvivalContext ctx)
    {
        double neutralSkinF = SkinTemperatureF(BaseCoreTempF);
        double sensibleLossW = MetabolismKcalPerDay(body, 1.0) / 24 / 0.86 * 0.75;
        return neutralSkinF - sensibleLossW / 1.8 * TotalThermalResistance(body, ctx) * 9.0 / 5.0;
    }

    internal static double WholeOrgansBasalKcalPerDay(BodyState body) => body.Kind == BodyKind.Human
        ? 370 + 21.6 * Math.Max(0, body.WeightKg - body.FatKg)
        : 70 * Math.Pow(body.WeightKg, 0.75);

    /// Kleiber for animals: Katch-McArdle gives a mammoth 84,600 kcal/day to Kleiber's 47,700.
    public static double MetabolismKcalPerDay(BodyState body, double activityFactor)
    {
        double bmr = WholeOrgansBasalKcalPerDay(body);
        double organs = 0;
        int count = 0;
        foreach (var r in body.Regions)
            foreach (var o in r.Organs) { organs += o.Condition; count++; }
        if (count == 0) throw new InvalidOperationException("A body with no organs has no metabolism");
        bmr *= 0.7 + 0.3 * organs / count;
        return bmr * activityFactor;
    }

    /// The one source for heat made and calories burned, so an effect's extra heat is always paid for.
    static double BurnKcalPerHour(BodyState body, double activityFactor) =>
        MetabolismKcalPerDay(body, activityFactor) / 24 * Effects.MetabolicHeatFactor(body);

    public static double BurnKcalPerMinute(BodyState body, double activityFactor) => BurnKcalPerHour(body, activityFactor) / 60;

    readonly record struct SweatResponse(double Severity, double ProducedMlPerHour, double EvaporatedMlPerHour)
    {
        public double CoolingKcalPerHour => EvaporatedMlPerHour * Wetness.EvaporativeKcalPerMl;
        public double SoakedMlPerHour => ProducedMlPerHour - EvaporatedMlPerHour;
    }

    /// Opens only once dilation is maxed; evaporates only as far as clothing lets it. Both near zero is heatstroke: water spent, no cooling.
    static SweatResponse Sweat(BodyState body, SurvivalContext ctx)
    {
        if (VasomotorTone(body.CoreTempF) < 1.0) return default;
        double severity = Math.Clamp((body.CoreTempF - SweatingThresholdF) / 4.0, 0, 1.0);
        double produced = MaxSweatMlPerHour * severity;
        double evaporatedPct = Math.Clamp(1 - ctx.WaterproofingLevel, 0, 1) * Math.Clamp(1 - Effects.Severity(body, EffectKind.Wet), 0, 1);
        return new SweatResponse(severity, produced, produced * evaporatedPct);
    }

    public static HeatBalance CalculateHeatBalance(BodyState body, SurvivalContext ctx)
    {
        const double specificHeatKcalPerKgF = 0.83, surfaceAreaM2 = 1.8;
        double deltaC = (SkinTemperatureF(body.CoreTempF) - (ctx.AirTempF + FireF(body, ctx))) * 5.0 / 9.0;
        double sensibleLossKcalPerHour = surfaceAreaM2 * deltaC / TotalThermalResistance(body, ctx) * 0.86;
        return new HeatBalance(
            BurnKcalPerHour(body, ctx.ActivityFactor),
            sensibleLossKcalPerHour,
            Sweat(body, ctx).CoolingKcalPerHour,
            body.WeightKg * specificHeatKcalPerKgF);
    }

    public static double TemperatureChangeFPerHour(BodyState body, SurvivalContext ctx) =>
        CalculateHeatBalance(body, ctx).DegreesFPerHour;

    /// A person's minute. Pure: Apply makes it so. The rng is not drawn here, kept for callers that pass one.
    public static SurvivalDelta Process(BodyState body, SurvivalContext ctx, int minutes, Rng rng)
    {
        var d = new SurvivalDelta();

        double burnKcalPerMinute = BurnKcalPerHour(body, ctx.ActivityFactor) / 60.0;
        d.CaloriesDeltaKcal = -burnKcalPerMinute * minutes;
        d.SleepDebtDeltaMinutes = SleepDebt.DeltaPerMinute(Person, body.SleepDebtMinutes, ctx.IsSleeping, CoughSleepPct(body)) * minutes;
        d.HydrationDeltaMl = -(WaterLossMlPerMinute(body, ctx.IsSleeping) + Effects.WaterLossMlPerHour(body) / 60) * minutes;

        ProcessTemperature(body, ctx, minutes, d);
        if (body.Kind == BodyKind.Human)
        {
            d.FrostbiteHandsLevel = FrostbiteLevelPerHour(body, ctx, ctx.HandsClo) / 60 * minutes;
            d.FrostbiteFeetLevel = FrostbiteLevelPerHour(body, ctx, ctx.FeetClo) / 60 * minutes;
            ProcessSore(body, ctx, minutes, d);
            ProcessStiff(body, ctx, minutes, d);
        }
        ProcessWetness(body, ctx, minutes, d);
        ProcessBloody(body, ctx, minutes, d);
        ProcessCough(body, minutes, d);
        ProcessDirty(body, ctx, minutes, d);

        double calories = body.CaloriesKcal + d.CaloriesDeltaKcal;

        ProcessStarvation(body, calories, d);
        ProcessLethal(body, minutes, d);
        ProcessRegeneration(body, ctx, minutes, d);

        return d;
    }

    public static SurvivalDelta ProcessTemperature(BodyState body, SurvivalContext ctx, int minutes)
    {
        var d = new SurvivalDelta();
        ProcessTemperature(body, ctx, minutes, d);
        return d;
    }

    /// Minute by minute, as buffer, withheld fire heat and skin tone all follow the core: one long step equals its minutes.
    static void ProcessTemperature(BodyState body, SurvivalContext ctx, int minutes, SurvivalDelta d)
    {
        double startCoreF = body.CoreTempF, startBufferPct = body.ClothingHeatBufferPct;
        double sweatSeverity = Sweat(body, ctx).Severity;
        try
        {
            for (int i = 0; i < minutes; i++)
            {
                var minute = new SurvivalDelta();
                ProcessTemperatureMinute(body, ctx, minute);
                d.CoreTempDeltaF += minute.CoreTempDeltaF;
                d.HydrationDeltaMl += minute.HydrationDeltaMl;
                d.ClothingHeatBufferDeltaPct += minute.ClothingHeatBufferDeltaPct;
                body.CoreTempF = startCoreF + d.CoreTempDeltaF;
                body.ClothingHeatBufferPct = startBufferPct + d.ClothingHeatBufferDeltaPct;
            }
        }
        finally
        {
            body.CoreTempF = startCoreF;
            body.ClothingHeatBufferPct = startBufferPct;
        }

        double core = startCoreF;
        if (core < ShiveringThresholdF)
            d.Effects.Add(EffectDrive.Worsen(EffectKind.Shivering, Math.Clamp((ShiveringThresholdF - core) / 5.0, 0.01, 1.0)));
        if (core < HypothermiaThresholdF)
            d.Effects.Add(EffectDrive.Worsen(EffectKind.Hypothermia, Math.Clamp((HypothermiaThresholdF - core) / 10.0, 0.01, 1.0)));
        if (core > HyperthermiaThresholdF)
            d.Effects.Add(EffectDrive.Worsen(EffectKind.Hyperthermia, Math.Clamp((core - HyperthermiaThresholdF) / 10.0, 0.01, 1.0)));
        if (sweatSeverity > 0.01)
            d.Effects.Add(EffectDrive.Worsen(EffectKind.Sweating, sweatSeverity));
    }

    static void ProcessTemperatureMinute(BodyState body, SurvivalContext ctx, SurvivalDelta d)
    {
        const int minutes = 1;
        var balance = CalculateHeatBalance(body, ctx);
        double coreDeltaF = balance.DegreesFPerHour / 60 * minutes;
        double capacityF = ctx.ClothingWeightKg * ThermalMassFPerKg;
        double buffer = body.ClothingHeatBufferPct;
        double bufferDelta = 0, fireFill = 0;
        double fireF = FireF(body, ctx);

        if (capacityF > 0)
        {
            if (fireF > 0 && buffer < 1.0)
                fireFill = Math.Min(fireF / 150.0 / capacityF * minutes, 1.0 - buffer);

            // The buffer delays chilling; it never holds an overheated body above its setpoint.
            if (coreDeltaF < 0 && body.CoreTempF <= BaseCoreTempF)
            {
                if (buffer > 0)
                {
                    double lossF = -coreDeltaF, storedF = buffer * capacityF;
                    if (storedF >= lossF) { bufferDelta = -lossF / capacityF; coreDeltaF = 0; }
                    else { bufferDelta = -buffer; coreDeltaF = -(lossF - storedF); }
                }
            }
            else if (coreDeltaF > 0 && buffer < 1.0)
            {
                double insulation = InsulationPct(body, ctx);
                if (insulation > 0)
                    bufferDelta = Math.Min(coreDeltaF * insulation / (1 - insulation), (1.0 - buffer) * capacityF) / capacityF;
            }
        }

        var sweat = Sweat(body, ctx);
        d.CoreTempDeltaF += coreDeltaF;
        d.HydrationDeltaMl -= sweat.ProducedMlPerHour / 60.0 * minutes;
        d.ClothingHeatBufferDeltaPct += bufferDelta + fireFill;
    }

    /// The one drying rule (Wetness.DryingPerHour), at the body: a fire's heat fades out toward sweating.
    static double DryingPctPerHour(BodyState body, SurvivalContext ctx)
    {
        // Wind speeds evaporation; it cannot create it. Beside a pit it is the wind past the pit's walls; anywhere else (a torch included) the sheltered wind.
        double windLevel = ctx.FireBonusF > 0 ? ctx.FireDryingWindLevel ?? ctx.WindLevel : ctx.WindLevel;
        return Wetness.DryingPerHour(FireF(body, ctx), ctx.AirTempF, windLevel, falling: ctx.Precipitation != Precipitation.None);
    }

    static void ProcessWetness(BodyState body, SurvivalContext ctx, int minutes, SurvivalDelta d)
    {
        double keptOutLevel = 1 - ctx.WaterproofingLevel;
        double exposedPct = 1 - ctx.OverheadCoverLevel;
        double perMinute = 0;

        perMinute += Wetness.FallingPerMinute(ctx.Precipitation, ctx.PrecipitationPct) * exposedPct * keptOutLevel;

        // Sweat that could not evaporate: work hard, soak your layers, stop, and freeze in them.
        perMinute += Sweat(body, ctx).SoakedMlPerHour / 60.0 / Wetness.MlPerFullSoak;

        // The ground: a roof does not drain the puddle you are standing in.
        perMinute += ctx.GroundWettingPctPerMinute * (1 - ctx.GroundProtectionLevel) * keptOutLevel;

        double wetness = Effects.Severity(body, EffectKind.Wet);
        double next = Math.Clamp(wetness + perMinute * minutes - DryingPctPerHour(body, ctx) / 60.0 * minutes, 0, 1);
        d.Effects.Add(EffectDrive.Level(EffectKind.Wet, next));
    }

    /// No floor: documentation/decisions/2026-11-21-no-effect-needs-a-missing-treatment.md.
    static void ProcessBloody(BodyState body, SurvivalContext ctx, int minutes, SurvivalDelta d)
    {
        double bloody = Effects.Severity(body, EffectKind.Bloody), bleeding = Bleeding.Level(body);
        if (bloody <= 0 && bleeding <= 0) return;
        // Drying in proportion runs out to nothing only slowly; the last smear dries at a steady rate.
        double dryingPerHour = Math.Max(bloody * BloodyDryingPctPerHour, BloodyLastSmearDryingPerHour) * (FireF(body, ctx) > 0 ? 2 : 1);
        // Always set, however faint: gated at a threshold, it would restart from zero every minute and never build up.
        d.Effects.Add(EffectDrive.Level(EffectKind.Bloody, Math.Clamp(bloody + (BloodyPerBleedingHour * bleeding - dryingPerHour) / 60.0 * minutes, 0, 1)));
    }

    /// Per hour: gained from a full bleed; share dried; least dried. Butchering's 0.5 is gone in ~5 hours, 2.5 by a fire.
    const double BloodyPerBleedingHour = 0.15, BloodyDryingPctPerHour = 1.0, BloodyLastSmearDryingPerHour = 0.01;

    /// Always set, however faint, as Bloody is. No floor: decisions/2026-11-21-no-effect-needs-a-missing-treatment.md.
    static void ProcessCough(BodyState body, int minutes, SurvivalDelta d)
    {
        double cough = Effects.Severity(body, EffectKind.Cough), chill = Effects.Severity(body, EffectKind.Hypothermia);
        if (cough <= 0 && chill <= 0) return;
        double fadePerHour = CoughFadePerHour * Effects.FadeFactor(body, EffectKind.Cough);
        d.Effects.Add(EffectDrive.Level(EffectKind.Cough, Math.Clamp(cough + (CoughPerHypothermiaHour * chill - fadePerHour) / 60.0 * minutes, 0, 1)));
    }

    /// Per hour. Four hours at Hypothermia 0.2 is a cough of about 0.7, gone in a day and a half. Starting values.
    const double CoughPerHypothermiaHour = 1.0, CoughFadePerHour = 0.02;

    public static double CoughSleepPct(BodyState body) => 1 - CoughSleepLevel * Effects.Severity(body, EffectKind.Cough);

    const double CoughSleepLevel = 0.5;

    /// Never fades: washing is the only way off.
    static void ProcessDirty(BodyState body, SurvivalContext ctx, int minutes, SurvivalDelta d)
    {
        double perHour = DirtyPerHour + Sweat(body, ctx).ProducedMlPerHour / 1000 * DirtyPerSweatLiter;
        Drift(body, EffectKind.Dirty, perHour, minutes, d);
    }

    static void Drift(BodyState body, EffectKind kind, double perHour, int minutes, SurvivalDelta d) =>
        d.Effects.Add(EffectDrive.Level(kind, Math.Clamp(Effects.Severity(body, kind) + perHour / 60.0 * minutes, 0, 1)));

    /// Fully dirty in about ten days of living unwashed; a hard hour's half litre of sweat adds half a day's.
    const double DirtyPerHour = 0.004, DirtyPerSweatLiter = 0.1;

    static void ProcessSore(BodyState body, SurvivalContext ctx, int minutes, SurvivalDelta d)
    {
        double buildPerHour = SorePerActivityHour * Math.Max(0, ctx.ActivityFactor - Hold.Busy.ActivityFactor);
        double fadePerHour = ctx.IsSleeping ? SoreFadePerSleepingHour : SoreFadePerAwakeHour;
        Drift(body, EffectKind.Sore, buildPerHour - fadePerHour, minutes, d);
    }

    /// Per hour: gained per activity level above light work (walking +1%, chopping +1.9%); faded awake; faded asleep (8 hours clear 48%).
    const double SorePerActivityHour = 0.006, SoreFadePerAwakeHour = 0.005, SoreFadePerSleepingHour = 0.06;

    static void ProcessStiff(BodyState body, SurvivalContext ctx, int minutes, SurvivalDelta d)
    {
        double perHour = ctx.IsSleeping ? StiffPerGroundSleepingHour * (1 - ctx.GroundProtectionLevel) : -StiffFadePerAwakeHour;
        Drift(body, EffectKind.Stiff, perHour, minutes, d);
    }

    /// Per hour: gained asleep on bare ground (8 hours give 60%); faded awake.
    const double StiffPerGroundSleepingHour = 0.075, StiffFadePerAwakeHour = 0.6;

    public static void Wash(BodyState body)
    {
        double washed = Effects.Severity(body, EffectKind.Dirty) + Effects.Severity(body, EffectKind.Bloody);
        Effects.Set(body, EffectKind.Dirty, 0);
        Effects.Set(body, EffectKind.Bloody, 0);
        Effects.Set(body, EffectKind.Wet, Effects.Severity(body, EffectKind.Wet) + WashWetLevel + WashWetPerSeverityWashed * washed);
    }

    const double WashWetLevel = 0.05, WashWetPerSeverityWashed = 0.15;

    static void ProcessStarvation(BodyState body, double calories, SurvivalDelta d)
    {
        if (calories >= 0) return;
        d.CaloriesDeltaKcal += -calories;
        (d.FatBurnedKg, d.MuscleBurnedKg, _) = ReserveBurn(body, -calories);
    }

    /// While muscle lasts fat nears zero and never reaches it; what one tissue cannot give the other pays, so UnpaidKcal means both are gone.
    internal static (double FatKg, double MuscleKg, double UnpaidKcal) ReserveBurn(BodyState body, double deficitKcal)
    {
        double musclePct = ForbesConstantKg / (ForbesConstantKg + Math.Max(0, body.FatKg));
        double lostKg = deficitKcal / (musclePct * KcalPerKgMuscle + (1 - musclePct) * KcalPerKgFat);
        double fatKg = Math.Min(Math.Max(0, body.FatKg), (1 - musclePct) * lostKg);
        double muscleKg = Math.Min(Math.Max(0, body.MuscleKg), (deficitKcal - fatKg * KcalPerKgFat) / KcalPerKgMuscle);
        double left = deficitKcal - fatKg * KcalPerKgFat - muscleKg * KcalPerKgMuscle;
        double moreFatKg = Math.Min(Math.Max(0, body.FatKg) - fatKg, Math.Max(0, left) / KcalPerKgFat);
        fatKg += moreFatKg;
        return (fatKg, muscleKg, Math.Max(0, left - moreFatKg * KcalPerKgFat));
    }

    /// At rest a person lives about three days without water, and a day once half its muscle is spent.
    const double DehydratedDamagePerHour = 0.03, StarvingDamagePerHour = 1 / 24.0;
    const double ColdHeartFailurePerHour = 0.8, ColdHeartFailureF = 82.0;

    public static readonly Cause TheCold = new(null, "the cold"), Thirst = new(null, "thirst"), Starvation = new(null, "starvation"),
        BloodLoss = new(null, "blood loss");

    /// Read as the minute begins, so a forecast is exactly what the survival step charges.
    public static (double ColdPerHour, double ThirstPerHour, double HungerPerHour) LethalRates(BodyState body, Species species) => (
        HypothermiaDamagePerHour(body.CoreTempF),
        body.HydrationMl > 0 ? 0 : DehydratedDamagePerHour,
        StarvingToDeath(body, species) ? StarvingDamagePerHour : 0);

    public static bool StarvingToDeath(BodyState body, Species species) => StarvedBelow(body, species, LethalMuscleOfFreshPct);

    public static bool StarvedBelow(BodyState body, Species species, double freshPct) =>
        body.CaloriesKcal <= 0 && body.MuscleKg < freshPct * SpeciesTable.FreshMuscleKg(species, body);

    /// Fourth power of how far the core has fallen toward 82 °F: days at 90 °F, hours at 85 °F, under an hour past 82 °F. One continuous curve.
    static double HypothermiaDamagePerHour(double coreF)
    {
        if (coreF >= HypothermiaThresholdF) return 0;
        double fallen = (HypothermiaThresholdF - coreF) / (HypothermiaThresholdF - ColdHeartFailureF);
        return ColdHeartFailurePerHour * Math.Pow(fallen, 4);
    }

    static void ProcessLethal(BodyState body, int minutes, SurvivalDelta d)
    {
        var (cold, thirst, hunger) = LethalRates(body, Species.Human);
        if (cold > 0) d.Damage.Add(new DamageInfo(cold / 60.0 * minutes, DamageType.Internal, BodyTarget.Heart, By: TheCold));
        if (thirst > 0) d.Damage.Add(new DamageInfo(thirst / 60.0 * minutes, DamageType.Internal, BodyTarget.Brain, By: Thirst));
        if (hunger > 0) d.Damage.Add(new DamageInfo(hunger / 60.0 * minutes, DamageType.Internal, BodyTarget.Heart, By: Starvation));
    }

    /// Nothing heals, asleep or awake, while dying of the cold, thirst or starvation, or a naked sleeper at -40 °F would live the night.
    static void ProcessRegeneration(BodyState body, SurvivalContext ctx, int minutes, SurvivalDelta d)
    {
        bool healed = IsWhole(body);
        bool bloodFull = body.BloodPct >= 1.0;
        if (healed && bloodFull) return;
        double pace = HealingPace(body);
        if (pace <= 0) return;
        if (!bloodFull) d.BloodHealedPct = BloodHealedPct(pace, minutes);
        if (!healed) d.HealDays = minutes / 60.0 * pace * (ctx.IsSleeping ? SleepHealingFactor(body, ctx) : 1) / NormalDayHealingHours;
    }

    /// The injuries.json day, in hours of waking healing: fed, watered, warm, awake 16 h (short of tired) and asleep 8 h in a NormalDayBedding.
    internal static double NormalDayHealingHours =>
        24 - Person.SleepHoursPerDay + Person.SleepHoursPerDay * SleepHealingPerHour / BaseHealingPerHour
            * ShallowSleepQualityPct * Shelters.Beddings[NormalDayBedding].QualityPct;

    internal const BeddingKind NormalDayBedding = BeddingKind.MossPadded;

    const double BloodHealingShare = 0.5;
    static double BloodHealedPct(double pace, int minutes) => BaseHealingPerHour / 60.0 * minutes * pace * BloodHealingShare;

    static double HealingPace(BodyState body) => LethalRates(body, Species.Human) != (0, 0, 0) ? 0
        : Deprivations.HealingPct(body) * TissueReads.Digestion(body) * Effects.HealingFactor(body);

    internal static bool IsWhole(BodyState body) => body.Regions.All(r => r.Condition >= 1.0 && r.Organs.All(o => o.Condition >= 1.0));

    /// A forecast, healing awake as now and nothing else changing; bleeding that never stops is followed for a day.
    public static double LowestBloodPct(BodyState body)
    {
        double healPerMinute = BloodHealedPct(HealingPace(body), 1);
        double blood = body.BloodPct, lowest = blood, untilHours = Math.Min(Bleeding.HoursUntilStops(body), 24);
        for (int m = 0; m < untilHours * 60 && blood > 0; m++)
        {
            blood = Math.Max(0, Math.Min(1.0, blood + healPerMinute) - Bleeding.MlPerHourIn(body, (m + 1) / 60.0) / 60 / BloodVolumeMl(body));
            lowest = Math.Min(lowest, blood);
        }
        return lowest;
    }

    /// Up to sixtyfold waking healing, by sleep quality: how tired, how good the bed, how dry, how clear the chest.
    static double SleepHealingFactor(BodyState body, SurvivalContext ctx)
    {
        double quality = (ShallowSleepQualityPct + (1 - ShallowSleepQualityPct) * SleepDebt.TiredSeverity(Person, body.SleepDebtMinutes)) * ctx.BeddingQualityPct;
        double wetness = Effects.Severity(body, EffectKind.Wet);
        if (wetness > 0.2) quality *= 1 - wetness * 0.5;
        quality *= CoughSleepPct(body);
        return SleepHealingPerHour / BaseHealingPerHour * quality;
    }

    const double SleepHealingPerHour = 6.0;
    const double ShallowSleepQualityPct = 0.7;

    public static void Apply(BodyState body, SurvivalDelta d, Rng rng)
    {
        body.CaloriesKcal = Math.Max(0, body.CaloriesKcal + d.CaloriesDeltaKcal);
        body.HydrationMl = Math.Max(0, body.HydrationMl + d.HydrationDeltaMl);
        body.SleepDebtMinutes = Math.Max(0, body.SleepDebtMinutes + d.SleepDebtDeltaMinutes);
        body.CoreTempF += d.CoreTempDeltaF;
        body.ClothingHeatBufferPct = Math.Clamp(body.ClothingHeatBufferPct + d.ClothingHeatBufferDeltaPct, 0, 1);
        body.FatKg = Math.Max(0, body.FatKg - d.FatBurnedKg);
        body.MuscleKg = Math.Max(0, body.MuscleKg - d.MuscleBurnedKg);
        body.BloodPct = Math.Min(1.0, body.BloodPct + d.BloodHealedPct);
        foreach (var hit in d.Damage) Damage(body, hit, rng);
        if (d.FrostbiteHandsLevel > 0 || d.FrostbiteFeetLevel > 0) Frostbite(body, d.FrostbiteHandsLevel, d.FrostbiteFeetLevel);
        if (d.HealDays > 0) Heal(body, d.HealDays);
    }

    /// woundsLived: a headless fight already lived this minute's bleeding and fading (BodyState.WoundsLivedThroughMinute).
    public static void Update(BodyState body, SurvivalContext ctx, Rng rng, bool woundsLived = false)
    {
        var d = Process(body, ctx, 1, rng);

        // Fade first, then this minute's levels: a level set this minute reads as the step computed it.
        if (!woundsLived)
        {
            Effects.Decay(body, 1, ctx.IsSleeping || ctx.IsRestingByFire);
            Bleeding.Clot(body, 1);
            Recover(body, 60);
        }
        Infection.Step(body, 1);
        Effects.Step(body, d.Effects, minutes: 0);

        d.CoreTempDeltaF += Effects.CoreTempFPerHour(body) / 60;
        double bleedMl = woundsLived ? 0 : Bleeding.MlPerHour(body) / 60;
        if (bleedMl > 0) d.Damage.Add(Bleed(body, bleedMl));

        Apply(body, d, rng);
        WellFed(body);
        // A mended body, person or animal, forgets who hurt it: a death days later is not the old wound's.
        if (body.WoundedBy != null && IsMended(body)) body.WoundedBy = null;
        Exhaustion(body, ctx, rng);
    }

    static void WellFed(BodyState body)
    {
        body.MinutesWithoutHunger = Deprivations.Has(body, Deprivation.Hungry) ? 0 : body.MinutesWithoutHunger + 1;
        Effects.Set(body, EffectKind.WellFed, body.MinutesWithoutHunger >= Effects.WellFedAfterHours * 60 ? 1 : 0);
    }

    /// One roll a minute lived, on the body's own stream, so a drop is the same however minutes are stepped.
    static void Exhaustion(BodyState body, SurvivalContext ctx, Rng rng)
    {
        int asleepLeft = AsleepMinutesLeft(body);
        if (asleepLeft > 0) SetAsleepMinutes(body, asleepLeft - 1);
        else if (!ctx.IsSleeping && SleepDebt.CollapsePctPerMinute(Person, body.SleepDebtMinutes) is var odds && odds > 0 && rng.NextDouble() < odds)
            SetAsleepMinutes(body, MinCollapseMinutes + rng.NextInt(MaxCollapseMinutes - MinCollapseMinutes + 1));
    }

    /// The unit of a saved Asleep severity: changing MaxCollapseMinutes is a change of meaning (Save.MeaningChange).
    const int MinCollapseMinutes = 15, MaxCollapseMinutes = 90;

    /// Dropped from exhaustion, not the chosen Sleep activity: it can only sleep it out (Sim).
    public static bool IsAsleep(BodyState body) => AsleepMinutesLeft(body) > 0;

    public static int AsleepMinutesLeft(BodyState body) => (int)Math.Round(Effects.Severity(body, EffectKind.Asleep) * MaxCollapseMinutes);

    static void SetAsleepMinutes(BodyState body, int minutes) => Effects.Set(body, EffectKind.Asleep, (double)minutes / MaxCollapseMinutes);

    internal static void Wake(BodyState body) => Effects.Set(body, EffectKind.Asleep, 0);

    /// Blood lost to wounds someone gave is theirs to answer for.
    static DamageInfo Bleed(BodyState body, double ml) => new(ml, DamageType.Bleed, BodyTarget.Blood, By: body.WoundedBy ?? BloodLoss);

    /// For a body outside the human survival model (an animal member): effects fade, wounds clot and bleed, sprint reserve refills, nothing else.
    public static void TickWounds(BodyState body, Rng rng)
    {
        Effects.Decay(body, 1);
        Bleeding.Clot(body, 1);
        Recover(body, 60);
        double bleedMl = Bleeding.MlPerHour(body) / 60;
        if (bleedMl > 0) Damage(body, Bleed(body, bleedMl), rng);
    }

    static IEnumerable<Region> OpenFrostbite(BodyState body) => body.Regions.Where(r => r.FrostbiteInjury is { IsOpen: true });

    public static readonly StopReason FellAsleep = StopReason.Interrupted("fell asleep"), WornOut = StopReason.Interrupted("exhausted"),
        WokeRested = StopReason.Finished("fully rested");

    const double WetTold = 0.10, WetOver = 0.05;

    public static StopReason? Tick(World world, Agent agent, SurvivalContext ctx, List<WorldEvent> events)
    {
        var body = agent.Body;
        if (!IsAlive(body)) throw new InvalidOperationException($"{agent.Id} is dead and cannot act");
        var kindsBefore = body.Effects.Select(e => e.Kind).ToList();
        bool bledBefore = Bleeding.IsBleeding(body);
        var bittenBefore = OpenFrostbite(body).ToList();
        double debtBefore = body.SleepDebtMinutes;
        double wetBefore = Effects.Severity(body, EffectKind.Wet);

        Update(body, ctx, world.Rng("body", agent.Id), woundsLived: world.Minute <= body.WoundsLivedThroughMinute);

        var kindsAfter = body.Effects.Select(e => e.Kind).ToList();
        // Endings first: hunger that ends Well fed reads as the change it is, not as both at once.
        bool bleeds = Bleeding.IsBleeding(body);
        if (bledBefore && !bleeds) events.Add(new BleedingStopped(world.Minute, agent.Id, agent.Tile));
        // Wet is told by its level, not its presence (damp ground always leaves a trace): past WetTold, and over below WetOver.
        double wetAfter = Effects.Severity(body, EffectKind.Wet);
        foreach (var k in kindsBefore.Except(kindsAfter)) if (k != EffectKind.Wet) events.Add(new EffectEnded(world.Minute, agent.Id, agent.Tile, k));
        if (body.WetTold && wetAfter < WetOver) events.Add(new EffectEnded(world.Minute, agent.Id, agent.Tile, EffectKind.Wet));
        if (!bledBefore && bleeds) events.Add(new BleedingStarted(world.Minute, agent.Id, agent.Tile));
        foreach (var k in kindsAfter.Except(kindsBefore)) if (k != EffectKind.Wet) events.Add(new EffectStarted(world.Minute, agent.Id, agent.Tile, k));
        if (wetAfter < WetOver) body.WetTold = false;
        else if (!body.WetTold && wetAfter > WetTold)
        {
            body.WetTold = true;
            if (wetBefore <= WetTold) events.Add(new EffectStarted(world.Minute, agent.Id, agent.Tile, EffectKind.Wet));
        }
        foreach (var r in OpenFrostbite(body).Except(bittenBefore))
            events.Add(new Frostbitten(world.Minute, agent.Id, agent.Tile, r.Name, r.FrostbiteInjury!.Site!.Value));

        if (!IsAlive(body))
        {
            MarkDead(body, world.Minute, CauseOfDeath(body));
            events.Add(new Died(world.Minute, agent.Id, agent.Tile));
            return StopReason.Died;
        }
        if (!ctx.IsSleeping && debtBefore < SleepDebt.FullMinutes(Person) && body.SleepDebtMinutes >= SleepDebt.FullMinutes(Person))
        {
            events.Add(new Exhausted(world.Minute, agent.Id, agent.Tile));
            return WornOut;
        }
        if (IsAsleep(body) && !kindsBefore.Contains(EffectKind.Asleep)) return FellAsleep;

        if (ctx.IsSleeping && debtBefore > 0 && body.SleepDebtMinutes == 0)
        {
            events.Add(new FullyRested(world.Minute, agent.Id, agent.Tile));
            return WokeRested;
        }
        return null;
    }
}
