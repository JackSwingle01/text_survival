namespace Survival;

/// One way an opinion moves (OpinionWriters), by one formula and no clocks. A kindness closes Share of the gap to Ceiling
/// from Floor up; a wrong (Drop above zero) brings the opinion down to Cap, then subtracts Drop.
public sealed record OpinionRow(OpinionCause Cause, double Ceiling = 0, double Share = 0, double Drop = 0, double Floor = -1, double Cap = 1, bool Kept = true)
{
    public double After(double now) =>
        Drop > 0 ? Math.Min(now, Cap) - Drop
        : now >= Floor && now < Ceiling ? now + (Ceiling - now) * Share
        : now;
}
