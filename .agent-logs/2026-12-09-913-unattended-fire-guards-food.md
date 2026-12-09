# #913: An unattended fire keeps animals off the food beside it

Hypothesis:
- Changes: Combat (CombatAI: a resolve against a tile's flames with nobody there, folded into WouldEnter; Combat.Boldness with no target), Fauna (WouldFeedAmong reads the fire alone too; carcass and body feeding and MeatAt go through it), Sim.Tests/Fire.
- Affects: today a fire guards a pile, rack, cache or carcass only through a person on its tile (Combat.WouldEnter → ResolveOnTile is null with no people); ravens and foxes ignore fire entirely (FearOfFlame is predators only); carcasses are not guarded even by people (FeedRefusal's Carcass arm has no WouldFeedAmong); a distant carcass is screened only by WalkerKeepsOff (another predator). Trip planning already runs StoreAt's WouldFeedAmong, so it follows once WouldFeedAmong reads the fire.
- Stays green: PileFeedingTests, StationFeedingTests, FireDeterrenceTests, KillChainTests (raven/fox carrion), ForecastTests, CacheTests.
- First red: a new PileFeedingTests test, a hungry wolf beside a strong unattended fire eats the pile over a night.

Revised (review): ravens and foxes have the "never" temperament (cap 0, no hunger bonus), so against any burning flame their resolve is below PressingEnterResolve at any hunger → kept as is: the spec says to weigh the fire "the way a person on the tile already is", and a person keeps them off at any hunger today; the starving-still-comes test uses a predator, as the acceptance says.
Revised (review): Attractor would send a raven to flesh beside a fire it now refuses, and it would wait there → Attractor drops tiles the animal would not feed on (WalkerKeepsOff and the fire rule); the fallback to a burning fire stays (ravens follow fires to what they leave).
Revised (review): mind.Fear is the max of the flame's fear (FearOfFlame) and a fight's (FearAfter), and Boldness scales by (1 − fear), so a predator on the fire's tile would count the flame twice and a starving wolf could feed beside no fire at all → the fire-only weighing counts fear only above the flame's own share, the same on its tile and from afar.
Revised (review): changing Combat.WouldEnter would also change HeldOff's meaning → WouldEnter stays people-only; a new Combat.WouldFeedOn adds the fire-alone weighing.
Revised (review): MeatAt, FeedHere and HeldKill read CanFeed → the fire rule goes into CanFeed (and FeedRefusal's Carcass and Body arms), so the forecast and the act read one rule.
Revised (review): a fire station's own food (meat cooking on a lit fire) is now guarded by that fire → intended, named in the PR.
Revised: one rule for every food on a tile (the spec) → people now guard a carcass and a body as they guard a pile (CanFeed, FeedRefusal, MeatAt read Combat.WouldFeedOn), where before a carcass on a tile with people was eaten regardless.
Revised: the comment ratchet and the parentheticals lint flagged the new doc comments, and "guards"/"nerve" are banned glossary words → rewrote them; StationFeedingTests' doc no longer says a fire deters only through people.
Revised: FOOD_BENCH, 20 seeds × 30 days, is byte-identical on main and the branch → the valley's NPC camps never leave food beside a fire nobody tends in those runs, so the rule shows only where a player leaves camp; reported as is.
Follow-up: ravens and foxes ("never" temperament) are kept off by any burning flame at any hunger, as people keep them off today; a hunger term for them would be a balance choice for Jack.
Revised (review): the fear gate counted all of the fear or none at the flame's share, a jump → fear now counts as what is left past the flame's share, Math.Max(0, Fear − min(1, deterrence)).
Revised (review): Boldness took a null target with the animal's own species as a placeholder → the public Boldness keeps its signature and delegates to a private one taking an optional (body, species) target.
Revised (review): KeptOff repeated ResolveOnTile's people query to pick its reason → it reads ResolveOnTile.
Revised (review): no test covered the spec's "a cache that lies open" → added AFox_TakesNothingFromAnOpenCache_BesideAStrongFire_AndEatsOnceItIsOut.
Revised (review): no lone predator, however starving, feeds beside a strong fire (wolf 1.5, bear 1.95 against a deterrence of 2.0); a starving pack does → kept: the spec's "a fed one keeps off a strong fire" is met, and the starving test uses a low fire; named in the PR.
