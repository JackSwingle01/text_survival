# loose-ends (#738, #589, #767, #901, #857): ten small fixes

Hypothesis:
- Changes: CombatAftermath/Carcass (bird yields), Shelter.Minute and Make.Minute (crippled stop), EnumCatchAllTests, docs, Forecasts/Pools (test-only members), WorkSession, Fauna boldness/signal names, BodySurvival WoundedBy, Cli PlaytestLog, Web view icon facet and main.js
- Affects: a bird's carcass yields Feather instead of Hide; a make or shelter job stops the minute hands or legs are lost; WoundedBy cleared when the attacker's wounds heal; save format (DoneKg dropped, renames)
- Stays green: fast suite, SaveFixtureTests after regeneration, web node suites
- First red: a new CombatAftermath test fails on a raven's carcass yielding no Feather

Revised: species data has no bird body plan or covering; the content model already lets specialYieldsKg replace the plain hide → feathers go in the raven's and ptarmigan's specialYieldsKg, Yields treats any named covering (hide, mammoth hide, feather) as the hide's replacement, and the isBird parameter is gone
Revised: CarcassTests' golden helper passed isBird → it passes the old 8% feather share as a special yield, same goldens
Revised: WorkSlowingTests passed isBird=false positionally → dropped the argument
Revised: verification.md no longer names BleedMlPerHour on main (fixed by #909) → only the backlog's two pointers changed
Follow-up: the backlog's Fauna idle entry names `Rest` and `Wait`, which are activities run by the shared mind now, not Fauna members; whether every herd idle is still one minute needs a recheck against Minds/Deciding
Revised: tests read Fauna.PileOrCacheSource, Fauna.HuntSource and Pools.ExpectedTree → rewritten against the public forecasts they wrapped: Fauna.StoreAt, Fauna.HuntAt with Fauna.Hunting, Pools.ExpectedChop for the whole tree on a world with the pool (CacheTests, ForecastTests, PileFeedingTests, HuntGateTests, WoodTests)
Revised: the sample world holds no WorkSession, so dropping DoneKg changes the format hash but not one line of sample-save.json; regenerating rewrote unrelated sample numbers (an NPC rest became sleep, float tails) → kept the committed fixture, which still round-trips
Revised: injuries already carry their By cause, so WoundedBy is cleared when no injury on the body was dealt by that attacker (by agent, or by the same cause when it names none), in Body.Update and in Fauna's animal minute alike, replacing both mended-body clears
Revised: SurvivalTests (BleedingOut_NamesWhoeverGaveTheWound, APersonWhoMends_ForgetsWhoHurtThem_AndFreezesOfTheCold) and KillChainTests.A_DeadPerson_KeepsWhatTheyDiedOf set WoundedBy with no wound by that attacker → their wounds now carry the attacker (Bleeding.Add takes an optional cause; the lost leg's injuries are the wolf's)
Follow-up: WoundedBy still copies a read: the bleed's cause could be read from the bleeding injuries' By and the field dropped, a save change
Revised: CliTests pinned the session commit to 40 hex digits → it allows a +dirty suffix, as Cli.csproj now stamps one on a changed tree
Revised: GameHostTests.A_fight_lists_the_grid_and_its_actions_and_a_round_takes_a_minute → also checks every fight verb carries an icon
Revised: the enum catch-all ratchet found no existing switch with the new shapes → exception list unchanged
Follow-up: GroundMemory.TrailTierAt is read only by tests and marks a design gap; left as it is for Jack to decide
