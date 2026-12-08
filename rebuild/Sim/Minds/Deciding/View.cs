namespace Survival;

internal sealed partial class Deciding
{
    // ---- what it knows ----

    AgentView? view;
    AgentView View => view ??= new(this, world, remembered: true);

    const int SearchTiles = 10;

    /// Its memory as the planner, its routes and its flee read it. A threat that outruns it is kept two tiles off, one it
    /// outruns one; where it just ran from stands as a threat for a while (Fauna.StartFleeing); one that shuns strangers of
    /// its own kind fears only the rivals it saw at its last look. Here it reads as it is, and a fire burning here holds threats
    /// off it. Hands that keep a camp plan near here or near camp; a body living off the land ranges as far as it knows. Not remembered: only the threats that outrun it, and where it just ran from.
    sealed class AgentView(Deciding d, World world, bool remembered) : WorldView(world, d.memory)
    {
        IReadOnlyList<(TileId At, int Reach)>? threats;

        protected override int ReachOf(Sighting threat) =>
            SpeciesTable.Of(threat.Species).Motion.TopSpeedMps > d.Stats.Motion.TopSpeedMps ? 2 : 1;

        protected override IReadOnlyList<(TileId At, int Reach)> Threats => threats ??= Read();

        IReadOnlyList<(TileId At, int Reach)> Read()
        {
            long since = Fauna.ShunsStrangers(d.Kind) ? World.Minute - Memories.GlanceMinutes : long.MinValue;
            var tiles = Reaches(d.memory.Threats(World.Minute).Where(s => s.Minute >= since)).Where(t => remembered || t.Reach > 1).ToList();
            if (d.mind.FledFrom is not TileId from || World.Minute - d.mind.FledMinute > Fauna.JustRanMinutes) return tiles;
            return [.. tiles, (from, 1)];
        }

        protected override bool Deterred(TileId tile) => tile == d.Here && d.BurningHere;
        // Here, hands cut ice to drink and melt snow at camp; a mouth drinks where water lies and eats snow (Fauna.WaterHere).
        public override bool OpenWater(TileId tile) => tile == d.Here && d.Hands ? Work.CanDrinkHere(World, tile) : base.OpenWater(tile);
        public override GroundSeen Ground(TileId tile) => tile == d.Here && d.Hands ? default : base.Ground(tile);
        public override bool InRange(TileId tile) =>
            !d.Hands || d.mind.Camp is not TileId camp || MapGen.Manhattan(tile, d.Here) <= SearchTiles || MapGen.Manhattan(tile, camp) <= SearchTiles;
    }
}
