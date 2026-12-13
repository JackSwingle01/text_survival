Last modified: 2026-12-13

# Animals read the slow world true and keep only what moves

Every agent knows the world through one memory interface (`IMemory`, decision
2026-12-07-one-mind-for-every-agent), perceives through `Memories` (a look on arriving and on the glance clock, through
`Noticing`) and writes what it takes in through that interface. Behind it are two implementations. A person's full
`Memory` keeps the map, the ground as last seen, piles, fires and dangers. `NativeMemory`, for an agent that knows the
land, reads the true state of anything that isn't an agent and changes over days or longer: terrain, water, ground, how
grazed a tile is, dens, trail wear. Of what moves it keeps only the agents that matter to it (threats and quarry) until
it sees them gone or elsewhere, as a person does, the carcasses, piles and caches it noticed until it sees them gone, and where it stood within the hour. The line
is pragmatic, not principled.

Full Memory per animal would cost tens of MB of save. A learned range was rejected because real
ranges are at or beyond the size of the map (wolf territories run 100-1,000+ km², and the map is
about 92 km²). People keep full Memory because the player sees and reasons about what a person knows. The
visible cost is that every caribou knows where the best pasture is; distance and crowding are what
keep them from all heading there.

Which implementation an agent has is a property set when it is made (`Mind.Memory`), never read off its kind: animals
are made with `NativeMemory`, and an NPC native to the valley could be too. Every mind and the planner read only the
interface (`OneMemoryArchitectureTests`), through a `WorldView` over it, so no system grows two variants and no NPC is
handed the true world. The fixed territory is gone with this; a den is the animal's camp, a place to rest.
