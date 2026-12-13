namespace Survival;

internal sealed partial class Deciding
{
    AgentView? view;
    AgentView View => view ??= new(this, world, remembered: true);

    const int SearchTiles = 10;

    /// Its memory as the planner, its routes and its flee read it: a threat that outruns it is kept two tiles off, one it
    /// outruns one (not remembered, only the first), and where it just ran from for a while. Hands that keep a camp plan
    /// near here or camp; a body living off the land ranges as far as it knows.
    sealed class AgentView(Deciding d, World world, bool remembered) : WorldView(world, d.memory)
    {
        IReadOnlyList<(TileId At, int Reach)>? threats;

        protected override int ReachOf(Sighting threat) =>
            SpeciesTable.Of(threat.Species).Motion.TopSpeedMps > d.Stats.Motion.TopSpeedMps ? 2 : 1;

        protected override IReadOnlyList<(TileId At, int Reach)> Threats => threats ??= Read();

        IReadOnlyList<(TileId At, int Reach)> Read()
        {
            long since = Fauna.ShunsStrangers(d.Kind) ? World.Minute - Memories.GlanceMinutes : long.MinValue;
            List<(TileId At, int Reach)>? tiles = null;
            foreach (var s in d.memory.Threats(World.Minute))
                if (s.Minute >= since && ReachOf(s) is var reach && (remembered || reach > 1)) (tiles ??= []).Add((s.Tile, reach));
            if (d.mind.FledFrom is AgentId from && World.Minute - d.mind.FledMinute <= Fauna.JustRanMinutes
                && d.memory.Sightings.FirstOrDefault(s => Memories.Holds(s, from)) is { Value: { } seen })
                (tiles ??= []).Add((seen.Tile, 1));
            return tiles ?? (IReadOnlyList<(TileId At, int Reach)>)[];
        }

        protected override bool Deterred(TileId tile) => tile == d.Here && d.BurningHere;
        protected override bool HeldOff(TileId tile) => !Fauna.Fleeing(d.mind) && d.HeldOff(tile);
        public override bool OpenWater(TileId tile) => tile == d.Here && d.Hands ? Work.CanDrinkHere(World, tile) : base.OpenWater(tile);
        public override GroundSeen Ground(TileId tile) => tile == d.Here && d.Hands ? default : base.Ground(tile);
        public override bool InRange(TileId tile) => InRange(tile, d.Here);

        public bool InRange(TileId tile, TileId standing) =>
            !d.Hands || d.mind.Camp is not TileId camp || MapGen.Manhattan(tile, standing) <= SearchTiles || MapGen.Manhattan(tile, camp) <= SearchTiles;
    }
}
