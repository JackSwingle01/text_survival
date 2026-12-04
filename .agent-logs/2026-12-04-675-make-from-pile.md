# #675: Make from the tile's pile as well as the pack

Hypothesis:
- Changes: `Making` (rebuild/Sim/Things/Make.cs): its stores are the pack, then the tile's pile when no condition bars it (as PickUp's refusal); one pure draw plan (which store, resource, pieces or kilos) feeds the refusals (MissingMaterial, WetMaterial, Alternatives/Covers), Begin's taking (pile through Items.TakeFrom, the one way things leave a pile) and the view; `ViewBuilder.MakeOf` marks an input drawn from the pile `(pile)`; Npc.MakeRemedy's fetch-off-the-pile branch goes (dead: a pile that covers no longer refuses).
- Affects: every recipe, carried and placed, for player and NPCs: refusals and MissingResource shortfalls count the pile; taking off the pile emits PickedUp (narrated "take ... from the pile", Taken off one's own camp, as PickUp does); Offer's "with X" variants count the pile.
- Stays green: MakeTests, CampBuildsTests, ShelterTests, VerbsTests, NPC remedy and fire tests, GameHostTests, CliTests.
- First red: a new CampBuildsTests test with 6 branches on the tile's pile and none in the pack fails on the refusal "you need 6 pine branches".

Revised (review): a chosen variant ("with flint") and "pack first" collide when the pack holds one alternative and the pile the chosen one → the chosen alternative is drawn first (pack, then pile), the rest pack before pile, in the order listed.
Revised (review): a carried make taking off the pile would carry the pack past its capacity (a carried project weighs in the pack) → refused "no room in your pack for the X from the pile" when the pile's share does not fit the pack's room; not asked for by the ticket, chosen to keep the pack's limit.
Revised (review): WetMaterial checked the pack's lightest pieces in AnyOf order, not the pieces Prefer takes → it checks the very draws Begin takes (pack and pile, Prefer honoured); placed recipes now check it too, through PlacedRefusal, as nothing exempted them.
Revised (review): an input split between piece and weight forms keeps today's rule (the first listed form if pack and pile together cover it), even where the pack alone covers the other form → left as is; no recipe mixes forms except bindings (1 sinew or 50 g fibre).
Revised: taking off the pile goes through Items.TakeFrom, so it is narrated "take ... from the pile" and, off one's own camp, is Taken (theft by the memory's rule), as PickUp is → kept: the same rule as picking up.
Revised: Npc.MakeRemedy's fetch-off-the-pile branch is dead once a covering pile no longer refuses → removed.
Revised: the "(pile)" mark goes on an input when any of it would come off the pile, split or whole; the ticket names only the one mark.
Revised: the comment ratchet put Make.cs and Npc.cs over 10% → cut the comments that restated the code (MakeRemedy's doc, Stores.InOrder's, TakeMaterials').
Follow-up: GameHostTests.The_daylight_countdown_runs_out_when_work_goes_dark fails on main as well (at 21:00 the page shows 0 min of light, and work is not too dark); not touched here.
Follow-up: not checked on the page in Chrome: no `?scenario=` puts a recipe's input on the pile (the camp pile holds firewood, which no recipe takes); a scenario with branches on the camp pile would let shots.mjs show the mark. The page prints MakeDto.Materials as given, as the CLI does, and the CLI run shows it.
Follow-up: the NPC planner (Npc.Offers) leaves out the pile at the build site as a source; with refusals now counting it, the shortfall it plans for already subtracts that pile, so nothing changes, but the exclusion may now be stale.
Revised: Making.Alternatives was public with no caller outside Make.cs → made private, taking the stores (pack and pile).
Revised (review): FromPile worked out "begun" a third time → one Making.Begun, used by both refusals and FromPile.
Revised (review): an NPC with a full pack once fetched a remedy's making off the pile into its pack; it now makes it straight off the pile, or is refused for want of room when the result is carried → kept, the same rule the player has.
