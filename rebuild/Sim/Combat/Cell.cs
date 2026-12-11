using System.Numerics;

namespace Survival;

/// A cell on the tactical grid: one metre square.
public readonly record struct Cell(int X, int Y)
{
    internal Vector2 Vector => new(X, Y);
    public double DistanceTo(Cell other) => Vector2.Distance(Vector, other.Vector);
    internal Vector2 DirectionTo(Cell other) => other.Vector - Vector;
    internal Cell Move(Vector2 direction, float metres) =>
        direction == Vector2.Zero ? this : Of(Vector + Vector2.Normalize(direction) * metres);
    internal Cell Toward(Cell target, float metres) => Move(target.Vector - Vector, metres);
    internal Cell Away(Cell target, float metres) => Move(Vector - target.Vector, metres);
    static Cell Of(Vector2 v) => new((int)Math.Round(v.X), (int)Math.Round(v.Y));
}
