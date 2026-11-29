# #343: Injuries are the record

Hypothesis:
- Changes: Body.cs (Tissue.Condition derived; Region holds Injuries; Wound records an Injury per blow; Heal lays its amount onto injuries), Fauna.Mend (same, flat pace), Tune/Fights.cs set-up, Web ViewBuilder + Cli status (injury names), save fixture.
- Affects: damage resolution (Take reads the derived condition), Body.Heal (worst region first, skin→muscle→bone→organs, damage units scaled by toughness×size), Fauna.Mend (flat 0.0002 condition a minute on every tissue, destroyed organs skipped), BodyTiers.IsWhole (exactly-1 shortcut), save shape of Tissue. Bleeding stays an effect; nothing else stores condition. No body screen lists wounds today (scout): ViewBuilder shows capacities and vitality only.
- Stays green: CombatGoldenTests, CombatTests, BodyTests, SurvivalTests, HerdTests, the fast suite; save fixture after regeneration.
- First red: new InjuryTests fail to compile on missing Region.Injuries / InjuryKind.
Revised (review): Wound read region.Condition before the injury was on the region → the blow's injury goes on the region at its first loss and each loss updates that tissue's cached sum at once.
Revised (review): 1 − Σdamage leaves ulp residues where today gives exactly 0 → derived condition snaps to 0 within 1e-12; healing zeroes a tissue's damage within 1e-12 of its total and drops spent entries; the recorded table checks conditions at 1e-12 and destroyed/whole exactly (not bit-exact: the sum is a different float expression from today's running subtraction).
Revised (review): targeted blows draw no numbers, so a peeked rng gave repeat sites → the site's peek mixes in the region's index and injury count; the shared stream is still not advanced.
Revised (review): Bleed aimed at a region would have become an internal injury of skin → throws; Poison maps to internal.
Revised (review): per-tissue recount in per-minute mending → recount only the tissue changed, index loops, no LINQ.
Revised: internal harm (starvation, thirst, cold) lands each minute → it merges into the region's one internal injury, made at its first internal harm.
Revised: no body screen lists wounds today → injury names go into the web body panel's DTO and the CLI status as a list.
Revised: crafting's outcome effect was already a record named Injury → renamed SelfInjury, so Injury is the body's record (GLOSSARY).
Revised: parity table (Fixtures/injury-parity.txt, 377 lines from main) → passes with conditions and severities at 1e-12; regions, effect kinds, mended and alive exact; one bone main left at 5.6e-17 reads 0 (destroyed in arithmetic), every later line agrees.
Revised: 77 test lines in 21 test files (and Tune/Fights.cs) set tissue.Condition directly → they call Body.SetCondition(body, tissue, x), which replaces the tissue's damage with one injury; BodyTests' Destroy/SetLayers take the body; assertions unchanged.
Revised: MakeTests built the crafting effect Injury → SelfInjury (rename only).
Revised: SaveFixtureTests.SampleWorld had no injured body → its player takes a cut on the left arm and internal harm to the heart, so the fixture holds both injury shapes.
Revised: WhereThingsGoTests requires saved enums by name → InjuryKind and InjurySite carry JsonStringEnumConverter.
Revised: CommentHygiene's 10% ratchet failed on Body.cs → injury types and blow/description helpers moved to Sim/Injuries.cs, comments trimmed.
Revised (review): injury words were built in C# → InjuryKind and InjurySite tables in names.json; the phrase is Names.Injury, the list Names.Injuries, read by both the CLI and the web host.
Revised (review): Mend/Lower took a "pct" that is subtracted → named conditionDelta.
Revised (review): Poison mapped to the shared internal injury while it passes through skin and muscle → Poison throws like Bleed (nothing deals it today).
Revised (review): Region.Injuries' public init skipped the recount → private init, [JsonInclude]: only a load sets it, and it recounts.
Revised (review): the helper "Wounding" used the word the GLOSSARY avoids in code → Blow; SiteOf reads TissueReads.IsArm/IsLeg instead of a third copy.
Revised (review): the spec reviewer found no cost measurement → HerdTests+NpcTests+FaunaTests twice each in Release: main 78.1 s, 74.8 s; branch 75.3 s, 73.5 s.
Follow-up: the web body panel's Injuries section was not screenshotted (needs the wasm-tools SDK and shots.mjs); Host.Tests pass on the DTO.
Follow-up: the NPC bench (20 seeds, 60 days) was not run against baselines; the parity table and an identical CLI run on seed 1 stand in. `NPC_BENCH=1 dotnet test rebuild/Sim.Tests -c Release --filter "FullyQualifiedName~NpcBenchReport" --logger "console;verbosity=detailed"`.
Revised (review): Names may not read TissueReads (CapacityReadTests) → Region.IsArm/IsLeg, read by TissueReads, SiteOf and Names.Injury; InjurySite.Whole's words are "whole" (Content refuses an empty row) and are never shown.
