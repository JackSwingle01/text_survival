namespace Survival;

/// The kinds a carcass can give. Reads no content tables, so the check that loads them can ask.
static class CarcassYields
{
    public static readonly IReadOnlyList<Resource> OfAnyBody = [Resource.RawMeat, Resource.RawFat, Resource.Bone, Resource.Sinew, Resource.Hide];

    public static IEnumerable<Resource> Possible(IEnumerable<IEnumerable<Resource>> speciesSpecials) =>
        OfAnyBody.Concat(speciesSpecials.SelectMany(s => s)).Distinct();
}
