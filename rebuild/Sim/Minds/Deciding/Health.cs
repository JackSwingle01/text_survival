using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    const int DressingsKept = 2;

    /// Bleeding out with no dressing: asleep by the fire at camp, or home to it while it bleeds, unless another stat is
    /// Critical too. At camp, a dressing made for an undressed wound, then DressingsKept in the pack while any harm is left.
    /// At Need (a festering wound, a bleed, a fever): a remedy made from what it carries, else the medicine foraged.
    Pursuit ForHealth(Priority priority)
    {
        if (TreatFromPack() is { } treat) return treat;
        if (priority == Priority.Critical)
        {
            if (PrioritiesNow.Goals.Any(s => s != Goal.Health && PrioritiesNow[s] == Priority.Critical)) return Pursuit.Lacking("a dressing, with another stat Critical");
            if (AtCamp) return BurningHere && SleepHere() is { } mend ? mend : Pursuit.Lacking("a dressing, or a fire to mend asleep by");
            if (Bleeding.IsBleeding(Body) && WalkTo(Camp) is { } home) return home with { ForecastMinutes = FromHere().MinutesTo(Camp, double.PositiveInfinity), At = Camp };
            return Pursuit.Lacking("a dressing, away from camp");
        }
        if (Infection.Festers(Body) && MakeRemedy(CleanserRecipes) is { } cleanser) return cleanser;
        bool dressingWanted = AtCamp ? UndressedWounds().Any() || DressingsCarried() < DressingsKept : priority >= Priority.Need && UndressedBleeds().Any();
        if (dressingWanted && MakeRemedy(DressingRecipes) is { } make) return make;
        if (priority < Priority.Need) return default;
        var raw = RawRemediesWanted().ToList();
        if (raw.Count == 0) return Pursuit.Lacking(Effects.Has(Body, EffectKind.Fever) ? "anything but time against a fever" : "a dressing or its makings");
        return ForageMedicine(raw, priority);
    }

    IEnumerable<Injury> UndressedWounds() => Body.Regions.SelectMany(r => r.Injuries).Where(i => i.IsOpen && i.Dressed == null);
    IEnumerable<Injury> UndressedBleeds() => UndressedWounds().Where(i => i.BleedingLevel > 0);

    static double Stanch(Resource remedy) => Remedies.DressingOf(remedy)!.StanchLevel;
    static double Cleanse(Resource remedy) => Remedies.DressingOf(remedy)!.CleanseLevel;

    /// Carried dressings that stanch and leave a wound dressed, strongest first.
    IEnumerable<Resource> DressingsInPack() => Items.KgByResource(pack).Keys
        .Where(r => Remedies.LeavesDressed(r) && Stanch(r) > 0 && Remedies.HasADose(pack, r))
        .OrderByDescending(Stanch).ThenBy(r => r);

    Next? TreatFromPack() => CleanseFromPack() ?? DressFromPack();

    /// The stanch detour: bleeding out with a dressing carried, it dresses the bleed where it stands, its plan waiting.
    PlanStep? StanchStep() => Stanched() != null ? new PlanStep(StepVerb.Stanch, Here) : null;

    Move? Stanched() => PrioritiesNow[Goal.Health] == Priority.Critical && DressFromPack() is { } dress ? AsMove(dress) : null;

    /// The strongest carried dressing on the worst wound undressed, or on a bleed dressed with a weaker stancher; never over a cleanser.
    Next? DressFromPack()
    {
        foreach (var remedy in DressingsInPack())
            foreach (var (region, index) in Remedies.Targets(Body, remedy).Where(t => t.Region.Injuries[t.Index] is var i
                && (i.Dressed is not { } on || i.BleedingLevel > 0 && Stanch(on.Remedy) < Stanch(remedy) && Cleanse(on.Remedy) <= 0)))
                if (Use(remedy, region, index) is { } use) return use;
        return null;
    }

    /// The strongest carried cleanser on the worst festering wound; first a stronger one made, when the makings are carried
    /// (raw usnea is a weak cleanser, and the makings of a poultice).
    Next? CleanseFromPack()
    {
        if (!Infection.Festers(Body)) return null;
        var carried = Items.KgByResource(pack).Keys.Where(r => Remedies.DressingOf(r) is { CleanseLevel: > 0 } && Remedies.HasADose(pack, r))
            .OrderByDescending(Cleanse).ThenBy(r => r).ToList();
        double best = carried.Count > 0 ? Cleanse(carried[0]) : 0;
        foreach (var r in CleanserRecipes.Where(r => Cleanse(r.Result.Resource!.Value) > best))
            if (Allowed<Make>(m => MakesIt(m, r.Id)) is { } make) return new(make, Verbs.UntilDoneMinutes, r.Minutes);
        foreach (var remedy in carried)
            foreach (var (region, index) in Remedies.Targets(Body, remedy).Where(t => t.Region.Injuries[t.Index].Festers))
                if (Use(remedy, region, index) is { } use) return use;
        return null;
    }

    Next? Use(Resource remedy, Region region, int index)
    {
        return Allowed<UseRemedy>(u => u.Remedy == remedy && u.Region == region.Name && u.Injury == index) is { } use ? new(use, Work.DressMinutes, Work.DressMinutes) : null;
    }

    int DressingsCarried() => DressingRecipes.Sum(r => Items.Count(pack, r.Result.Resource!.Value));

    static readonly Recipe[] DressingRecipes = [.. Recipes.ByHand
        .Where(r => r.Result.Resource is Resource res && Remedies.LeavesDressed(res) && Stanch(res) > 0)
        .OrderByDescending(r => Stanch(r.Result.Resource!.Value)).ThenBy(r => r.Id, StringComparer.Ordinal)];

    static readonly Recipe[] CleanserRecipes = [.. Recipes.ByHand
        .Where(r => r.Result.Resource is Resource res && Remedies.DressingOf(res) is { CleanseLevel: > 0 })
        .OrderByDescending(r => Cleanse(r.Result.Resource!.Value)).ThenBy(r => r.Id, StringComparer.Ordinal)];

    static readonly HashSet<Resource> Made = [.. Recipes.All.Select(r => r.Result.Resource).OfType<Resource>()];

    /// The raw medicines that would answer what is wrong now: cleansers for a festering wound, stanchers for an undressed bleed.
    IEnumerable<Resource> RawRemediesWanted()
    {
        bool festers = Infection.Festers(Body), bleeds = UndressedBleeds().Any();
        return Items.Resources.Where(x => x.Value.Dressing is { } d && !Made.Contains(x.Key) && (festers && d.CleanseLevel > 0 || bleeds && d.StanchLevel > 0))
            .Select(x => x.Key).Order();
    }

    Pursuit ForageMedicine(IReadOnlyList<Resource> raw, Priority priority)
    {
        var req = new Req("medicine", raw, _ => 1, raw.Max(r => Remedies.DoseKg(r) ?? Items.Resources[r].MinPieceKg), ForageFocus.Medicine);
        if (GatherSite(req, Goal.Health, priority) is not var (tile, leaf)) return LookFor("medicine", priority);
        var step = tile == Here ? Do(leaf) : WalkTo(tile);
        double trip = FromHere().Minutes[tile] + leaf.WorkMinutes;
        return step is { } s ? s with { ForecastMinutes = trip, At = tile, Trip = [leaf] } : NoStep();
    }

    Next? MakeRemedy(Recipe[] recipes)
    {
        foreach (var r in recipes)
            if (Pick<Make>(m => MakesIt(m, r.Id)) is (var make, null)) return new(make, Verbs.UntilDoneMinutes, r.Minutes);
        return null;
    }
}
