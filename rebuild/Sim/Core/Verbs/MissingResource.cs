namespace Survival;

/// Kg is what gathering would have to make up; Count, for a discrete shortfall, the pieces short.
public sealed record MissingResource(IReadOnlyList<Resource> AnyOf, double Kg, int Count = 0) : Missing
{
    public MissingResource(Resource resource, double kg) : this([resource], kg) { }
}
