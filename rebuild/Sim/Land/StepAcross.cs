namespace Survival;

/// What the map alone says of one step between neighbours: who may take it, and the minutes its edge costs. Never 0 once packed.
internal readonly record struct StepAcross(int Packed)
{
    const int Known = 1, Walkable = 2, Flyable = 4, EdgeShift = 3;

    public bool OnFoot => (Packed & Walkable) != 0;
    public bool InFlight => (Packed & Flyable) != 0;
    public int EdgeMinutes => Packed >> EdgeShift;

    public static int Pack(bool onFoot, bool inFlight, int edgeMinutes) =>
        edgeMinutes << EdgeShift | (inFlight ? Flyable : 0) | (onFoot ? Walkable : 0) | Known;
}
