namespace Survival;

/// The mean of the faculties but vision, each as its share of a fresh body of the species and sex, read with no
/// surroundings (no dark, wet or load). One a fresh body lacks (a wolf's dexterity) is left out.
internal static class Fitness
{
    static readonly int SexCount = Enum.GetValues<Sex>().Length;

    /// Built once on first use, by the type initializer: thread-safe.
    static readonly Faculties.FacultyRead[] Fresh = [.. Enum.GetValues<Species>().SelectMany(s => Enum.GetValues<Sex>().Select(sex =>
        Faculties.Unhindered(SpeciesTable.Average(s, sex))))];

    static Faculties.FacultyRead FreshOf(Species species, Sex sex) =>
        Fresh[(int)species * SexCount + (int)(species == Species.Human ? sex : Sex.Male)];

    /// A faculty as its share of a fresh body of the species and sex, read with no surroundings and held at
    /// one for a body better than fresh. Zero for a faculty a fresh body lacks (a wolf's dexterity).
    internal static double Share(BodyState body, Species species, Faculty faculty)
    {
        double whole = FreshOf(species, body.Sex).Of(faculty);
        return whole > 0 ? TissueReads.Clamp01(Faculties.Unhindered(body).Of(faculty) / whole) : 0;
    }

    internal static double Of(BodyState body, Species species)
    {
        var now = Faculties.Unhindered(body);
        var fresh = FreshOf(species, body.Sex);
        double sum = 0;
        int counted = 0;
        void Add(double faculty, double whole)
        {
            if (whole <= 0) return;
            sum += TissueReads.Clamp01(faculty / whole);
            counted++;
        }
        Add(now.Strength, fresh.Strength);
        Add(now.Speed, fresh.Speed);
        Add(now.Dexterity, fresh.Dexterity);
        Add(now.Perception, fresh.Perception);
        return sum / counted;
    }
}
